const WILDCARD_SEGMENT = "*";

/**
 * Builds a test for "is this path one of the declared routes?" from the route list written at build time.
 * A route is a directory-style path in which `*` stands for exactly one non-empty segment, so `/news/` followed by `*` and a slash matches `/news/hello/`.
 *
 * @param {string[]} routes
 * @returns {(path: string) => boolean}
 */
export function createRouteMatcher(routes) {
  const patterns = routes.map((route) => route.split("/"));
  return (path) => {
    const segments = path.split("/");
    return patterns.some((pattern) =>
      pattern.length === segments.length &&
      pattern.every((expected, index) =>
        expected === WILDCARD_SEGMENT ? isParameterValue(segments[index]) : expected === segments[index]));
  };
}

/**
 * A parameter stands for one non-empty segment. Hidden names are refused here as well, as a first line;
 * the rendering module applies the full list of names that are never served.
 *
 * @param {string} segment
 */
function isParameterValue(segment) {
  return segment !== "" && !segment.startsWith(".");
}

/**
 * The patterns that tell the platform which requests must reach the Worker before static files are tried.
 * A route without parameters is listed with and without its trailing slash; a route with parameters becomes a prefix.
 *
 * @param {string[]} routes
 * @returns {string[]}
 */
export function workerFirstPatterns(routes) {
  const patterns = routes.flatMap((route) => {
    const wildcard = route.indexOf(WILDCARD_SEGMENT);
    return wildcard < 0 ? [route.slice(0, -1), route] : [route.slice(0, wildcard + 1)];
  });
  return [...new Set(patterns)].sort();
}
