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
 * A parameter stands for one non-empty segment that is not a name a site never serves.
 * The rule is the one the rendering module applies; shared test cases keep the two from disagreeing.
 *
 * @param {string} segment
 */
function isParameterValue(segment) {
  const name = segment.toLowerCase();
  if (name === "" || name === ".well-known") {
    return name !== "";
  }
  return !name.startsWith(".") &&
    !name.endsWith(".env") &&
    name !== "agents.md" &&
    name !== "claude.md" &&
    !(name.startsWith("appsettings.") && name.endsWith(".json"));
}

/**
 * The patterns that tell the platform which requests must reach the Worker before static files are tried.
 * A route without parameters is listed with and without its trailing slash, except the root, which has no other form;
 * a route with parameters becomes a prefix. A pattern that a prefix already covers is left out: the platform refuses a list
 * with a redundant pattern.
 *
 * @param {string[]} routes
 * @returns {string[]}
 */
export function workerFirstPatterns(routes) {
  const patterns = routes.flatMap((route) => {
    const wildcard = route.indexOf(WILDCARD_SEGMENT);
    if (wildcard >= 0) {
      return [route.slice(0, wildcard + 1)];
    }
    return route === "/" ? [route] : [route.slice(0, -1), route];
  });
  const prefixes = patterns.filter((pattern) => pattern.endsWith(WILDCARD_SEGMENT)).map((pattern) => pattern.slice(0, -1));
  const isCovered = (pattern) => prefixes.some((prefix) => pattern.startsWith(prefix) && pattern !== prefix + WILDCARD_SEGMENT);
  return [...new Set(patterns)].filter((pattern) => !isCovered(pattern)).sort();
}
