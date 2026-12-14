import renderingModule from "./swibo-ssg-docs-edge.wasm";
import siteData from "./site-data.json";
import { createRenderer, formatTime, RenderStatus } from "./renderer.js";

const CACHE_STATE_HEADER = "x-swibo-ssg-cache";
const RENDERED_AT_HEADER = "x-swibo-ssg-rendered-at";
const DEFAULT_FRESH_SECONDS = 60;
const STORED_SECONDS = 30 * 24 * 60 * 60;
const WARM_UP_PATH = "/on-demand/";
const NOT_FOUND_PAGE_PATH = "/404";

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
  const started = createRenderer(renderingModule, new Uint8Array(siteData));
  started.render(WARM_UP_PATH, new Date(0));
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

export default {
  /**
   * Handles the requests that matched no static file: serves the page from the cache or renders it.
   *
   * @param {Request} request
   * @param {{ ASSETS: { fetch: typeof fetch }, SWIBO_SSG_FRESH_SECONDS?: string }} env
   * @param {{ waitUntil: (promise: Promise<unknown>) => void }} ctx
   */
  async fetch(request, env, ctx) {
    if (request.method !== "GET" && request.method !== "HEAD") {
      return new Response("Method Not Allowed\n", { status: 405, headers: { allow: "GET, HEAD" } });
    }

    const url = new URL(request.url);
    const path = decodePath(url.pathname);
    if (path === null || !couldBeOnDemandPage(path)) {
      return notFoundResponse(request, env);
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
        return isPageWithTrailingSlash(path, now)
          ? new Response(null, { status: 307, headers: { location: url.pathname + "/" + url.search } })
          : notFoundResponse(request, env);
      default:
        return failureResponse(rendered.body);
    }
  },
};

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
async function notFoundResponse(request, env) {
  const page = await env.ASSETS.fetch(new URL(NOT_FOUND_PAGE_PATH, request.url));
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

function isPageWithTrailingSlash(path, now) {
  return !path.endsWith("/") && render(path + "/", now).status === RenderStatus.rendered;
}

/**
 * Tells, without starting a render, whether a path has the shape of an on-demand page.
 * Pages are directory-style paths, so anything that names a file (`/.env`, `/favicon.ico`, `/wp-login.php`)
 * or a hidden directory (`/.git/config`) is answered without calling the rendering module or the cache.
 *
 * @param {string} path
 */
function couldBeOnDemandPage(path) {
  const segments = path.split("/");
  return !segments.at(-1).includes(".") && !segments.some((segment) => segment.startsWith("."));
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
