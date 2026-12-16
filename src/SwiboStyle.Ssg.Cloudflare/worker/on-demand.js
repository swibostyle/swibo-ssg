import { createRenderer, formatTime, RenderStatus } from "./renderer.js";
import { createRouteMatcher } from "./routes.js";
import { answerResponse, createTaskQueue, hasJsonBody, MAX_HOST_CALLS, performHostCall, readFormFields, readJsonBody } from "./forms.js";

const CACHE_STATE_HEADER = "x-swibo-ssg-cache";
const RENDERED_AT_HEADER = "x-swibo-ssg-rendered-at";
const DEFAULT_FRESH_SECONDS = 60;
const STORED_SECONDS = 30 * 24 * 60 * 60;
const DEFAULT_NOT_FOUND_PAGE_PATH = "/404";
const DEFAULT_MAX_FORM_BYTES = 64 * 1024;
const DEFAULT_MAX_JSON_BYTES = 1024 * 1024;
const NOTES_CACHE_NAME = "swibo-ssg-notes";
const NOTES_ORIGIN = "https://notes.swibo-ssg.invalid/";

/**
 * Builds the Worker of a site that renders some of its pages on demand and accepts its forms and JSON: the object a Worker script exports as its default.
 * Call it at the top level of the script, so that the rendering module starts while the Worker starts.
 *
 * @param {object} options
 * @param {WebAssembly.Module} options.module The rendering module, as the script imports it.
 * @param {Uint8Array} options.siteData The site data file written at build time.
 * @param {string[]} options.routes The on-demand routes written at build time, in wildcard form.
 * @param {string[]} [options.formRoutes] The routes of forms and JSON endpoints written at build time, in wildcard form.
 * @param {number} [options.maxFormBytes] The largest form body that is accepted.
 * @param {number} [options.maxJsonBytes] The largest JSON body that is accepted.
 * @param {number} [options.maxHostCalls] How many host calls one request or task may ask for before it is treated as a failure.
 * @param {string} [options.warmUpPath] An on-demand path that is rendered once while the Worker starts. No host call is performed for it.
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
  maxJsonBytes = DEFAULT_MAX_JSON_BYTES,
  maxHostCalls = MAX_HOST_CALLS,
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

  // Tells the module which request a host call belongs to. The warm-up requests use 0.
  let lastRequestId = 0;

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
   * Renders one page, performing the host calls its handler awaits. The page is for everyone, so it learns nothing about who asked.
   *
   * @param {string} path
   * @param {Date} now
   */
  function render(path, now, env, ctx) {
    const id = ++lastRequestId;
    return answer(callModule((started) => started.render(path, now, id)), id, createHost(env, ctx, { startsTasks: true }), path);
  }

  /**
   * What the module can ask for while it answers one request.
   */
  function createHost(env, ctx, { clientAddress = "", bearerToken = "", startsTasks = false } = {}) {
    let notes;
    const host = {
      variables: env,
      clientAddress,
      bearerToken,
      fetch: (resource, init) => fetch(resource, init),
      notes: {
        recall: async (key) => (await (notes ??= openNotes())).recall(key),
        remember: async (key, note, seconds) => (await (notes ??= openNotes())).remember(key, note, seconds),
      },
    };
    if (startsTasks) {
      host.tasks = createTaskQueue((path) => ctx.waitUntil(runTask(path, env, ctx)));
      host.startTask = host.tasks.start;
    }
    return host;
  }

  /**
   * Runs a task that a handler started. Nobody waits for it: a failure is only logged. A task cannot start another one.
   */
  async function runTask(path, env, ctx) {
    // The handler that started the task has finished. Yielding first lets its answer be sent.
    await new Promise((resolve) => setTimeout(resolve, 0));
    const id = ++lastRequestId;
    const started = callModule((module) => module.submit({ id, path, now: formatTime(new Date()), task: true }));
    const done = await answer(started, id, createHost(env, ctx), path);
    if (done.status === RenderStatus.noSuchPage) {
      console.error(`The site has no task at ${path}.`);
    } else if (done.status === RenderStatus.failed) {
      console.error(new TextDecoder().decode(done.body));
    }
  }

  /**
   * Performs the host calls a handler awaits, one at a time, until the module gives its answer.
   * The module keeps the suspended handler until the result is handed in. A handler that is never resumed, because
   * the request was cancelled or the module was restarted, is dropped by the module after a while.
   *
   * @param {{ status: number, body: Uint8Array }} first What the module answered when the request was handed to it.
   */
  async function answer(first, id, host, path) {
    try {
      let current = first;
      for (let calls = 0; current.status === RenderStatus.hostCallWanted; calls++) {
        if (calls >= maxHostCalls) {
          return { status: RenderStatus.failed, body: new TextEncoder().encode(`The handler of ${path} asked for more than ${maxHostCalls} host calls.`) };
        }
        const result = await performHostCall(JSON.parse(new TextDecoder().decode(current.body)), host);
        current = callModule((started) => started.resume(id, result));
      }
      return current;
    } finally {
      // A handler may await more host calls after it started a task. The task waits until the handler is done with all of them.
      host.tasks?.release();
    }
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
  async function regenerate(cache, cacheKey, path, now, env, ctx) {
    // Rendering is synchronous. Yielding first lets the stored page be returned before the render starts.
    await new Promise((resolve) => setTimeout(resolve, 0));
    const rendered = await render(path, now, env, ctx);
    if (rendered.status === RenderStatus.rendered) {
      await store(cache, cacheKey, rendered.body, now);
    } else if (rendered.status === RenderStatus.noSuchPage || rendered.status === RenderStatus.responded) {
      await cache.delete(cacheKey);
    } else {
      console.error(new TextDecoder().decode(rendered.body));
    }
  }

  /**
   * Answers a submitted form or JSON: the module decides, and the host calls its handler awaits are performed here.
   */
  async function submit(request, env, ctx, url, path) {
    if (!isFromThisSite(request, url)) {
      return refusalResponse(403);
    }

    const body = hasJsonBody(request) ? await readJsonBody(request, maxJsonBytes) : await readFormFields(request, maxFormBytes);
    if (body.refusal !== undefined) {
      return refusalResponse(body.refusal);
    }

    const host = createHost(env, ctx, {
      clientAddress: request.headers.get("cf-connecting-ip") ?? "",
      bearerToken: bearerTokenOf(request),
      startsTasks: true,
    });
    const id = ++lastRequestId;
    const first = callModule((started) => started.submit({ id, path, now: formatTime(new Date()), ...body }));
    const answered = await answer(first, id, host, path);
    switch (answered.status) {
      case RenderStatus.rendered:
        return new Response(answered.body, {
          headers: { "content-type": "text/html; charset=utf-8", "cache-control": "no-store" },
        });
      case RenderStatus.responded:
        return answerResponse(JSON.parse(new TextDecoder().decode(answered.body)));
      case RenderStatus.noSuchPage:
        return notFoundResponse(request, env, notFoundPagePath);
      default:
        return failureResponse(answered.body);
    }
  }

  /**
   * Handles the requests that matched no static file: serves the page from the cache or renders it, or answers a form.
   */
  async function handle(request, env, ctx) {
    const url = new URL(request.url);
    const path = decodePath(url.pathname);

    if (request.method === "POST" && path !== null) {
      // A program that posts JSON names an endpoint without the trailing slash as often as with it. A redirect would lose the body in some clients.
      const formPath = isFormRoute(path) ? path : !path.endsWith("/") && isFormRoute(path + "/") ? path + "/" : null;
      if (formPath !== null) {
        return submit(request, env, ctx, url, formPath);
      }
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

      ctx.waitUntil(regenerate(cache, cacheKey, path, now, env, ctx));
      return pageResponse(request, cached.body, cached.headers.get(RENDERED_AT_HEADER), "stale");
    }

    const rendered = await render(path, now, env, ctx);
    switch (rendered.status) {
      case RenderStatus.rendered:
        ctx.waitUntil(store(cache, cacheKey, rendered.body, now));
        return pageResponse(request, rendered.body, formatTime(now), "render");
      case RenderStatus.responded: {
        // An answer that is not a page, such as a redirect or "try again later", is for this request only and is not stored.
        const response = answerResponse(JSON.parse(new TextDecoder().decode(rendered.body)));
        return request.method === "HEAD" ? new Response(null, response) : response;
      }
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

/**
 * The token of an Authorization header with the Bearer scheme, or an empty string.
 */
function bearerTokenOf(request) {
  return /^Bearer\s+(.+)$/i.exec(request.headers.get("authorization") ?? "")?.[1] ?? "";
}

function refusalResponse(status) {
  return new Response(`The request was not accepted (${status}).\n`, {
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
