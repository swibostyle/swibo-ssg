#!/usr/bin/env node
// Checks the central promise of the project: the WebAssembly module renders an on-demand page
// to exactly the bytes that the site's program renders on regular .NET from the same input.
// Run scripts/build-site.sh first. Uses the dotnet on PATH, or the one that script installed.
import { execFileSync } from "node:child_process";
import { existsSync, mkdtempSync, readFileSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { createRenderer, formatTime, RenderStatus } from "../site/worker/lib/renderer.js";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const siteDataFile = join(root, "site/worker/site-data.json");
const moduleFile = join(root, "site/worker/swibo-ssg-docs-edge.wasm");
const onDemandPath = "/on-demand/";
const unknownPath = "/no-such-page/";
const now = new Date("2026-01-02T03:04:05Z");

const moduleLog = [];
const renderer = createRenderer(
  new WebAssembly.Module(readFileSync(moduleFile)),
  readFileSync(siteDataFile),
  { out: (line) => moduleLog.push(line), error: (line) => moduleLog.push(line) });

const failures = [];

// The page asks its host one question before it is rendered: when the form was last submitted.
const results = [{ outcome: "completed", body: "2026-01-02T03:00:00.0000000+00:00" }];
const asked = renderer.render(onDemandPath, now, 1);
if (asked.status !== RenderStatus.hostCallWanted) {
  failures.push(`The module did not ask its host before rendering ${onDemandPath} (status ${asked.status}).`);
}
const edge = results.reduce((_, result) => renderer.resume(1, result), asked);
if (edge.status !== RenderStatus.rendered) {
  failures.push(`The module did not render ${onDemandPath} (status ${edge.status}): ${new TextDecoder().decode(edge.body)}`);
} else {
  const expected = renderWithBuildProgram(onDemandPath, now, results);
  const firstDifference = findFirstDifference(expected, edge.body);
  if (firstDifference !== -1) {
    failures.push(
      `${onDemandPath} differs at byte ${firstDifference}: ` +
      `the build program wrote ${expected.length} bytes, the module ${edge.body.length} bytes.`);
  }
}

const unknown = renderer.render(unknownPath, now);
if (unknown.status !== RenderStatus.noSuchPage) {
  failures.push(`The module reported status ${unknown.status} for ${unknownPath} instead of "no such page".`);
}

if (failures.length > 0) {
  console.error([...failures, ...moduleLog].join("\n"));
  process.exit(1);
}

console.log(`${onDemandPath}: ${edge.body.length} bytes, identical on both hosts. ${unknownPath}: no such page.`);

function renderWithBuildProgram(path, time, results) {
  const file = join(mkdtempSync(join(tmpdir(), "swibo-ssg-render-")), "request.json");
  writeFileSync(file, JSON.stringify({ render: true, path, now: formatTime(time), results }));
  return execFileSync(
    findDotnet(),
    ["run", "--project", join(root, "site"), "--configuration", "Release", "--", "replay", file],
    { cwd: root, maxBuffer: 64 * 1024 * 1024, stdio: ["ignore", "pipe", "inherit"] });
}

function findDotnet() {
  const local = join(process.env.DOTNET_INSTALL_DIR ?? join(root, ".dotnet"), "dotnet");
  try {
    execFileSync("dotnet", ["--version"], { cwd: root, stdio: "ignore" });
    return "dotnet";
  } catch {
    if (existsSync(local)) {
      return local;
    }

    throw new Error("No .NET SDK for the solution was found on PATH or where scripts/build-site.sh installs it.");
  }
}

function findFirstDifference(expected, actual) {
  const shared = Math.min(expected.length, actual.length);
  for (let index = 0; index < shared; index++) {
    if (expected[index] !== actual[index]) {
      return index;
    }
  }

  return expected.length === actual.length ? -1 : shared;
}
