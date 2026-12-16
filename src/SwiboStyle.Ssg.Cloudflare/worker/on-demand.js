import { createRenderer, formatTime, RenderStatus } from "./renderer.js";
import { createRouteMatcher } from "./routes.js";

const CACHE_STATE_HEADER = "x-swibo-ssg-cache";
const RENDERED_AT_HEADER = "x-swibo-ssg-rendered-at";
const DEFAULT_FRESH_SECONDS = 60;
const STORED_SECONDS = 30 * 24 * 60 * 60;
const DEFAULT_NOT_FOUND_PAGE_PATH = "/404";

/**
 * Builds the Worker of a site that renders some of its pages on demand: the object a Worker script exports as its default.
 * Call it at the top level of the script, so that the rendering module starts while the Worker starts.
 *
 * @param {object} options
 * @param {WebAssembly.Module} options.module The rendering module, as the script imports it.
 * @param {Uint8Array} options.siteData The site data file written at build time.
 * @param {string[]} options.routes The on-demand routes written at build time, in wildcard form.
 * @param {string} [options.warmUpPath] An on-demand path that is rendered once while the Worker starts.
 * @param {string} [options.notFoundPagePath] The static page served with status 404.
 * @returns {{ fetch: (request: Request, env: { ASSETS: { fetch: typeof fetch }, SWIBO_SSG_FRESH_SECONDS?: string }, ctx: { waitUntil: (promise: Promise<unknown>) => void }) => Promise<Response> }}
 */
export function createOnDemandWorker({ module, siteData, routes, warmUpPath, notFoundPagePath = DEFAULT_NOT_FOUND_PAGE_PATH }) {
  const isOnDemandRoute = createRouteMatcher(routes);

  // Created while the Worker starts, so that no request pays for starting the .NET runtime.
  // The first render is several times slower than later ones, so one render is done here as well.
  // A failure here must not stop the Worker from starting: the next request tries again and reports the error.
  let renderer = tryStartRenderer();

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
    return started;
  }

  /**
   * Renders one page. A trap leaves the instance unusable, so the next call starts a new one.
   *
   * @param {string} path
   * @param {Date} now
   */
  function render(path, now) {
    try {
      renderer ??= startRenderer();
      return renderer.render(path, now);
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
   * Handles the requests that matched no static file: serves the page from the cache or renders it.
   */
  async function handle(request, env, ctx) {
    if (request.method !== "GET" && request.method !== "HEAD") {
      return new Response("Method Not Allowed\n", { status: 405, headers: { allow: "GET, HEAD" } });
    }

    const url = new URL(request.url);
    const path = decodePath(url.pathname);
    if (path === null) {
      return notFoundResponse(request, env, notFoundPagePath);
    }

    // Only declared routes reach the cache and the rendering module; everything else is answered from the path alone.
    if (!isOnDemandRoute(path)) {
      return !path.endsWith("/") && isOnDemandRoute(path + "/")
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
