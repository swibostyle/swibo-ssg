#!/usr/bin/env node
// Checks that the routes declared by the site and the routes the platform sends to the Worker are the same list.
// The platform reads its list from site/wrangler.jsonc, which is written by hand; this fails when it has drifted
// from site/worker/routes.json, which the build program writes. Run scripts/build-site.sh first.
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { createRouteMatcher, workerFirstPatterns } from "../site/worker/routes.js";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const routes = JSON.parse(readFileSync(join(root, "site/worker/routes.json"), "utf8")).onDemand;
const configured = JSON.parse(readFileSync(join(root, "site/wrangler.jsonc"), "utf8")).assets.run_worker_first ?? [];

const failures = [];

const expected = workerFirstPatterns(routes);
if (JSON.stringify([...configured].sort()) !== JSON.stringify(expected)) {
  failures.push(`assets.run_worker_first in site/wrangler.jsonc must be ${JSON.stringify(expected)}, but is ${JSON.stringify(configured)}.`);
}

const matcherCases = [
  [["/on-demand/"], "/on-demand/", true],
  [["/on-demand/"], "/on-demand", false],
  [["/on-demand/"], "/on-demand/extra/", false],
  [["/news/*/"], "/news/hello/", true],
  [["/news/*/"], "/news//", false],
  [["/news/*/"], "/news/", false],
  [["/news/*/"], "/news/a/b/", false],
  [["/news/*/"], "/News/hello/", false],
  [["/news/*/"], "/news/.env/", false],
  [[], "/", false],
];
for (const [patterns, path, matches] of matcherCases) {
  if (createRouteMatcher(patterns)(path) !== matches) {
    failures.push(`Routes ${JSON.stringify(patterns)} should ${matches ? "" : "not "}match ${path}.`);
  }
}

if (failures.length > 0) {
  failures.forEach((failure) => console.error(failure));
  process.exit(1);
}

console.log(`Routes sent to the Worker first: ${expected.join(", ") || "(none)"}`);
