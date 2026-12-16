#!/usr/bin/env node
// Checks that the routes declared by the site (on-demand pages and forms) and the routes the platform sends to the Worker are the same list.
// The platform reads its list from site/wrangler.jsonc, which is written by hand; this fails when it has drifted
// from site/worker/routes.json, which the build program writes. Run scripts/build-site.sh first.
// It also runs the route matching cases that the .NET tests run, so that the two matchers cannot disagree.
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { createRouteMatcher, workerFirstPatterns } from "../site/worker/lib/routes.js";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const manifest = JSON.parse(readFileSync(join(root, "site/worker/routes.json"), "utf8"));
const routes = [...manifest.onDemand, ...manifest.forms];
const configured = JSON.parse(readFileSync(join(root, "site/wrangler.jsonc"), "utf8")).assets.run_worker_first ?? [];

const failures = [];

const expected = workerFirstPatterns(routes);
if (JSON.stringify([...configured].sort()) !== JSON.stringify(expected)) {
  failures.push(`assets.run_worker_first in site/wrangler.jsonc must be ${JSON.stringify(expected)}, but is ${JSON.stringify(configured)}.`);
}

const matcherCases = JSON.parse(readFileSync(join(root, "tests/SwiboStyle.Ssg.Tests/RouteMatchingCases.json"), "utf8"));
for (const { wildcard, path, matches } of matcherCases) {
  if (createRouteMatcher([wildcard])(path) !== matches) {
    failures.push(`Route ${wildcard} should ${matches ? "" : "not "}match ${path}.`);
  }
}

const patternCases = [
  [["/"], ["/"]],
  [["/about/"], ["/about", "/about/"]],
  [["/news/*/", "/news/"], ["/news", "/news/*"]],
  [["/news/*/", "/news/*/comments/", "/news/archive/"], ["/news/*"]],
  [["/", "/books/*/", "/monthly/", "/monthly/*/*/"], ["/", "/books/*", "/monthly", "/monthly/*"]],
];
for (const [declared, patterns] of patternCases) {
  if (JSON.stringify(workerFirstPatterns(declared)) !== JSON.stringify(patterns)) {
    failures.push(`Routes ${JSON.stringify(declared)} should be sent to the Worker first as ${JSON.stringify(patterns)}.`);
  }
}

if (failures.length > 0) {
  failures.forEach((failure) => console.error(failure));
  process.exit(1);
}

console.log(`Routes sent to the Worker first: ${expected.join(", ") || "(none)"}`);
