import { createRenderer, formatTime, RenderStatus } from "./renderer.js";
import { createRouteMatcher } from "./routes.js";
import { answerResponse, MAX_HOST_CALLS, performHostCall, readFormFields } from "./forms.js";

const CACHE_STATE_HEADER = "x-swibo-ssg-cache";
const RENDERED_AT_HEADER = "x-swibo-ssg-rendered-at";
const DEFAULT_FRESH_SECONDS = 60;
const STORED_SECONDS = 30 * 24 * 60 * 60;
const DEFAULT_NOT_FOUND_PAGE_PATH = "/404";
const DEFAULT_MAX_FORM_BYTES = 64 * 1024;
const NOTES_CACHE_NAME = "swibo-ssg-notes";
const NOTES_ORIGIN = "https://notes.swibo-ssg.invalid/";

/**
 * Builds the Worker of a site that renders some of its pages on demand and accepts its forms: the object a Worker script exports as its default.
 * Call it at the top level of the script, so that the rendering module starts while the Worker starts.
 *
 * @param {object} options
 * @param {WebAssembly.Module} options.module The rendering module, as the script imports it.
 * @param {Uint8Array} options.siteData The site data file written at build time.
 * @param {string[]} options.routes The on-demand routes written at build time, in wildcard form.
 * @param {string[]} [options.formRoutes] The form routes written at build time, in wildcard form.
 * @param {number} [options.maxFormBytes] The largest form body that is accepted.
 * @param {string} [options.warmUpPath] An on-demand path that is rendered once while the Worker starts.
 * @param {string} [options.warmUpFormPath] A form path that answers an empty submission once while the Worker starts. No host call is performed for it.
 * @param {string} [options.notFoundPagePath] The static page served with status 404.
 * @returns {{ fetch: (request: Request, env: { ASSETS: { fetch: typeof fetch }, SWIBO_SSG_FRESH_SECONDS?: string }, ctx: { waitUntil: (promise: Promise<unknown>) => void }) => Promise<Response> }}
 */
export function createOnDemandWorker({
  module,
  siteData,
  routes,
  formRoutes = [],
  maxFormBytes = DEFAULT_MAX_FORM_BYTES,
  warmUpPath,
  warmUpFormPath,
  notFoundPagePath = DEFAULT_NOT_FOUND_PAGE_PATH,
}) {
  const isOnDemandRoute = createRouteMatcher(routes);
  const isFormRoute = createRouteMatcher(formRoutes);

  // Created while the Worker starts, so that no request pays for starting the .NET runtime.
  // The first render is several times slower than later ones, so one render is done here as well.
  // A failure here must not stop the Worker from starting: the next request tries again and reports the error.
  let renderer = tryStartRenderer();

  // Tells the module which submission a host call belongs to. The warm-up submission uses 0.
  let lastSubmissionId = 0;

  function tryStartRenderer() {
    try {
      return startRenderer();
    } catch (error) {
      console.error(String(error));
      return null;
    }
  }

  function startRenderer() {
    const started = createRenderer(module, siteData);
    if (warmUpPath !== undefined) {
      started.render(warmUpPath, new Date(0));
    }
    if (warmUpFormPath !== undefined) {
      started.submit({ id: 0, path: warmUpFormPath, now: formatTime(new Date(0)), fields: [] });
    }
    return started;
  }

  /**
   * Renders one page.
   *
   * @param {string} path
   * @param {Date} now
   */
  function render(path, now) {
    return callModule((started) => started.render(path, now));
  }

  /**
   * Runs one call into the module. A trap leaves the instance unusable, so the next call starts a new one.
   *
   * @param {(started: ReturnType<typeof createRenderer>) => { status: number, body: Uint8Array }} entry
   */
  function callModule(entry) {
    try {
      renderer ??= startRenderer();
      return entry(renderer);
    } catch (error) {
      renderer = null;
      return { status: RenderStatus.failed, body: new TextEncoder().encode(String(error)) };
    }
  }

  /**
   * Replaces a stored page after the response has been sent. A failure leaves the stored page as it is.
   */
  async function regenerate(cache, cacheKey, path, now) {
    // Rendering is synchronous. Yielding first lets the stored page be returned before the render starts.
    await new Promise((resolve) => setTimeout(resolve, 0));
    const rendered = render(path, now);
    if (rendered.status === RenderStatus.rendered) {
      await store(cache, cacheKey, rendered.body, now);
    } else if (rendered.status === RenderStatus.noSuchPage) {
      await cache.delete(cacheKey);
    } else {
      console.error(new TextDecoder().decode(rendered.body));
    }
  }

  /**
   * Answers a form submission: the module decides, and the host calls its handler awaits are performed here, one at a time.
   * The module keeps the suspended handler until the result is handed in. A handler that is never resumed, because
   * this request was cancelled or the module was restarted, is dropped by the module after a while.
   */
  async function submitForm(request, env, url, path) {
    if (!isFromThisSite(request, url)) {
      return refusalResponse(403);
    }

    const form = await readFormFields(request, maxFormBytes);
    if (form.refusal !== undefined) {
      return refusalResponse(form.refusal);
    }

    const host = {
      variables: env,
      clientAddress: request.headers.get("cf-connecting-ip") ?? "",
      fetch: (resource, init) => fetch(resource, init),
      notes: await openNotes(),
    };
    const id = ++lastSubmissionId;
    let answer = callModule((started) => started.submit({ id, path, now: formatTime(new Date()), fields: form.fields }));
    for (let calls = 0; ; calls++) {
      switch (answer.status) {
        case RenderStatus.rendered:
          return new Response(answer.body, {
            headers: { "content-type": "text/html; charset=utf-8", "cache-control": "no-store" },
          });
        case RenderStatus.responded:
          return answerResponse(JSON.parse(new TextDecoder().decode(answer.body)));
        case RenderStatus.noSuchPage:
          return notFoundResponse(request, env, notFoundPagePath);
        case RenderStatus.hostCallWanted: {
          if (calls >= MAX_HOST_CALLS) {
            return failureResponse(new TextEncoder().encode(`The form at ${path} asked for more than ${MAX_HOST_CALLS} host calls.`));
          }
          const result = await performHostCall(JSON.parse(new TextDecoder().decode(answer.body)), host);
          answer = callModule((started) => started.resume(id, result));
          break;
        }
        default:
          return failureResponse(answer.body);
      }
    }
  }

  /**
   * Handles the requests that matched no static file: serves the page from the cache or renders it, or answers a form.
   */
  async function handle(request, env, ctx) {
    const url = new URL(request.url);
    const path = decodePath(url.pathname);

    if (request.method === "POST" && path !== null && isFormRoute(path)) {
      return submitForm(request, env, url, path);
    }
    if (request.method !== "GET" && request.method !== "HEAD") {
      const allowed = path !== null && isFormRoute(path) ? "GET, HEAD, POST" : "GET, HEAD";
      return new Response("Method Not Allowed\n", { status: 405, headers: { allow: allowed } });
    }
    if (path === null) {
      return notFoundResponse(request, env, notFoundPagePath);
    }

    // Only declared routes reach the cache and the rendering module; everything else is answered from the path alone.
    if (!isOnDemandRoute(path)) {
      // The page of a form can be a static file, which the platform did not serve because the form's path comes here first.
      if (isFormRoute(path)) {
        return env.ASSETS.fetch(request);
      }
      return !path.endsWith("/") && (isOnDemandRoute(path + "/") || isFormRoute(path + "/"))
        ? new Response(null, { status: 307, headers: { location: url.pathname + "/" + url.search } })
        : notFoundResponse(request, env, notFoundPagePath);
    }

    const now = new Date();
    const cache = caches.default;
    const cacheKey = new Request(url.origin + url.pathname);
    const cached = await cache.match(cacheKey);
    if (cached) {
      const ageSeconds = (now.getTime() - Date.parse(cached.headers.get(RENDERED_AT_HEADER))) / 1000;
      if (ageSeconds < freshSeconds(env)) {
        return pageResponse(request, cached.body, cached.headers.get(RENDERED_AT_HEADER), "hit");
      }

      ctx.waitUntil(regenerate(cache, cacheKey, path, now));
      return pageResponse(request, cached.body, cached.headers.get(RENDERED_AT_HEADER), "stale");
    }

    const rendered = render(path, now);
    switch (rendered.status) {
      case RenderStatus.rendered:
        ctx.waitUntil(store(cache, cacheKey, rendered.body, now));
        return pageResponse(request, rendered.body, formatTime(now), "render");
      case RenderStatus.noSuchPage:
        return notFoundResponse(request, env, notFoundPagePath);
      default:
        return failureResponse(rendered.body);
    }
  }

  return { fetch: handle };
}

function store(cache, cacheKey, body, renderedAt) {
  return cache.put(cacheKey, new Response(body, {
    headers: {
      "content-type": "text/html; charset=utf-8",
      "cache-control": `public, max-age=${STORED_SECONDS}`,
      [RENDERED_AT_HEADER]: formatTime(renderedAt),
    },
  }));
}

function pageResponse(request, body, renderedAt, cacheState) {
  return new Response(request.method === "HEAD" ? null : body, {
    headers: {
      "content-type": "text/html; charset=utf-8",
      "cache-control": "public, max-age=0, must-revalidate",
      [RENDERED_AT_HEADER]: renderedAt,
      [CACHE_STATE_HEADER]: cacheState,
    },
  });
}

/**
 * Serves the static "not found" page with status 404.
 * The static assets could do this by themselves, but then browser navigations to a path without a file
 * would get that page without this Worker ever being called, and on-demand pages could not be reached.
 */
async function notFoundResponse(request, env, notFoundPagePath) {
  const page = await env.ASSETS.fetch(new URL(notFoundPagePath, request.url));
  return new Response(request.method === "HEAD" ? null : page.body, {
    status: 404,
    headers: { "content-type": "text/html; charset=utf-8", "cache-control": "no-store" },
  });
}

/**
 * Whether a submission was not sent by a page of another site using the visitor's browser.
 * Browsers say where a request comes from in Sec-Fetch-Site. Older ones only send Origin, which a referrer policy
 * can blank out, so it is consulted only when the first header is missing. A request with neither is not from a browser.
 */
function isFromThisSite(request, url) {
  const fetchSite = request.headers.get("sec-fetch-site");
  if (fetchSite !== null) {
    return fetchSite === "same-origin";
  }
  const origin = request.headers.get("origin");
  return origin === null || origin === url.origin;
}

function refusalResponse(status) {
  return new Response(`The form was not accepted (${status}).\n`, {
    status,
    headers: { "content-type": "text/plain; charset=utf-8", "cache-control": "no-store" },
  });
}

/**
 * The notes that forms leave for later submissions, kept in the platform's cache.
 * The cache is local to one location of the platform and may drop entries early, which is all a note promises.
 */
export async function openNotes() {
  const cache = await caches.open(NOTES_CACHE_NAME);
  // The key goes into the query, not the path: URL parsing would fold the keys "." and ".." into the same path.
  const keyOf = (key) => new Request(NOTES_ORIGIN + "?key=" + encodeURIComponent(key));
  return {
    recall: async (key) => {
      const stored = await cache.match(keyOf(key));
      return stored ? await stored.text() : null;
    },
    remember: (key, note, seconds) =>
      cache.put(keyOf(key), new Response(note, { headers: { "cache-control": `max-age=${seconds}` } })),
  };
}

function failureResponse(message) {
  console.error(new TextDecoder().decode(message));
  return new Response("Internal Server Error\n", {
    status: 500,
    headers: { "content-type": "text/plain; charset=utf-8", "cache-control": "no-store" },
  });
}

function decodePath(pathname) {
  try {
    return decodeURI(pathname);
  } catch {
    return null;
  }
}

function freshSeconds(env) {
  const configured = Number.parseFloat(env.SWIBO_SSG_FRESH_SECONDS);
  return configured >= 0 ? configured : DEFAULT_FRESH_SECONDS;
}
