#!/usr/bin/env node
// Checks form handling end to end, without the platform: the Worker script and the WebAssembly module answer
// submissions here in Node.js, with the platform's cache and the outside world replaced by stand-ins.
// It also checks the central promise for forms: the module answers a submission with exactly the bytes
// that the build program gives on regular .NET. Run scripts/build-site.sh first.
import { execFileSync } from "node:child_process";
import { existsSync, mkdtempSync, readFileSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { answerResponse, createTaskQueue, performHostCall, readFormFields } from "../site/worker/lib/forms.js";
import { createOnDemandWorker, openNotes } from "../site/worker/lib/on-demand.js";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const siteDataFile = join(root, "site/worker/site-data.json");
const routes = JSON.parse(readFileSync(join(root, "site/worker/routes.json"), "utf8"));
const origin = "https://docs.example";
const formUrl = origin + "/form/";

const failures = [];
const check = (condition, message) => {
  if (!condition) {
    failures.push(message);
  }
};

const notes = new Map();
const cache = {
  match: async (request) => (notes.has(request.url) ? new Response(notes.get(request.url)) : undefined),
  put: async (request, response) => void notes.set(request.url, await response.text()),
};
globalThis.caches = { default: { match: async () => undefined, put: async () => {} }, open: async () => cache };

const worker = createOnDemandWorker({
  module: new WebAssembly.Module(readFileSync(join(root, "site/worker/swibo-ssg-docs-edge.wasm"))),
  siteData: readFileSync(siteDataFile),
  routes: routes.onDemand,
  formRoutes: routes.forms,
});
const env = { ASSETS: { fetch: async () => new Response("not found page") } };
const ctx = { waitUntil: () => {} };

const post = (body, headers = {}) =>
  worker.fetch(new Request(formUrl, {
    method: "POST",
    headers: { "content-type": "application/x-www-form-urlencoded", ...headers },
    body,
  }), env, ctx);

const empty = await post("name=");
const emptyPage = await empty.text();
check(empty.status === 200 && empty.headers.get("cache-control") === "no-store", "An invalid submission is answered with a page that is not stored.");
check(emptyPage.includes('role="alert"') && notes.size === 0, "An invalid submission shows an error and asks for no host call.");

const first = await (await post("name=%3Cb%3EAoi")).text();
check(first.includes("こんにちは、&lt;b&gt;Aoi さん。") && first.includes("しばらく送信がありませんでした"), "The first accepted submission is greeted, with its input encoded.");
check(notes.size === 1, "An accepted submission leaves one note.");
const second = await (await post("name=Aoi")).text();
check(second.includes("にも送信がありました"), "The next submission is told about the note.");

check((await post("name=Aoi", { origin: "https://other.example" })).status === 403, "A submission from another origin is refused.");
check((await post("name=Aoi", { origin })).status === 200, "A submission from the same origin is accepted.");
check((await post("name=Aoi", { origin, "sec-fetch-site": "cross-site" })).status === 403, "A submission that the browser marks as from another site is refused.");
check((await post("name=Aoi", { origin, "sec-fetch-site": "same-site" })).status === 403, "A submission from another origin of the same site is refused.");
check((await post("name=Aoi", { origin: "null", "sec-fetch-site": "same-origin" })).status === 200, "A submission that the browser marks as from this origin is accepted, even when its origin is blanked out.");
check((await post("name=Aoi", { "content-type": "text/plain" })).status === 415, "A body that is not a form is refused.");
check((await post("name=" + "a".repeat(70_000))).status === 413, "A form that is too large is refused.");
check((await worker.fetch(new Request(origin + "/on-demand/", { method: "POST", body: "" }), env, ctx)).status === 405, "A path without a form does not accept a submission.");
check((await worker.fetch(new Request(formUrl), env, ctx)).status === 200, "The page of the form is rendered on request.");
check((await (await worker.fetch(new Request(origin + "/on-demand/"), env, ctx)).text()).includes("に送信されました"), "A page whose component asks its host is rendered with what the host answered.");

const formOnly = createOnDemandWorker({
  module: new WebAssembly.Module(readFileSync(join(root, "site/worker/swibo-ssg-docs-edge.wasm"))),
  siteData: readFileSync(siteDataFile),
  routes: [],
  formRoutes: routes.forms,
  warmUpFormPath: "/form/",
});
check(await (await formOnly.fetch(new Request(formUrl), env, ctx)).text() === "not found page", "The page of a form that is not rendered on request comes from the static files.");
check((await formOnly.fetch(new Request(origin + "/form"), env, ctx)).headers.get("location") === "/form/", "A form path without its trailing slash is redirected.");
check((await (await formOnly.fetch(new Request(formUrl, { method: "POST", headers: { "content-type": "application/x-www-form-urlencoded" }, body: "name=Aoi" }), env, ctx)).text()).includes("こんにちは、Aoi さん。"), "A Worker with forms only answers submissions.");

const multipart = new FormData();
multipart.set("name", "Aoi");
multipart.set("file", new Blob(["x"]), "x.txt");
const read = await readFormFields(new Request(formUrl, { method: "POST", body: multipart }), 65_536);
check(JSON.stringify(read.fields) === '[["name","Aoi"]]', "Files are dropped from a multipart form.");

const sent = [];
const host = {
  variables: { VERIFY_SECRET: "s3cret", HOOK_URL: "https://hook.example/in", EMPTY: "" },
  clientAddress: "192.0.2.1",
  fetch: async (url, init) => {
    sent.push({ url, ...init });
    return new Response("ok".repeat(40_000), { status: 202 });
  },
  notes: { recall: async () => null, remember: async () => { throw new Error("full"); } },
};
const literal = (text) => ({ literal: text });
const posted = await performHostCall({
  call: "postForm",
  url: literal("https://verify.example/check"),
  fields: [
    { name: "secret", value: { variable: "VERIFY_SECRET" } },
    { name: "token", value: literal("a&b") },
    { name: "ip", value: { clientAddress: true } },
  ],
}, host);
check(posted.outcome === "completed" && posted.status === 202 && posted.body.length === 65_536, "A request is sent and its response is reported, cut to the limit.");
check(sent[0]?.body === "secret=s3cret&token=a%26b&ip=192.0.2.1" && sent[0].method === "POST", "Variables and the client address are filled in by the host.");
const json = await performHostCall({ call: "postJson", url: { variable: "HOOK_URL" }, json: '{"a":1}' }, host);
check(json.outcome === "completed" && sent[1]?.url === "https://hook.example/in" && sent[1].body === '{"a":1}', "A URL can come from a variable.");
for (const name of ["MISSING", "EMPTY", "constructor"]) {
  const result = await performHostCall({ call: "postJson", url: { variable: name }, json: "{}" }, host);
  check(result.outcome === "unconfigured", `Nothing is sent when the variable ${name} is not configured.`);
}
check(sent.length === 2, "Calls with a missing variable send nothing.");
await performHostCall({ call: "postForm", url: literal("https://verify.example/check"), fields: [{ name: "ip", value: { clientAddress: true } }, { name: "empty", value: literal("") }] }, { ...host, clientAddress: "" });
check(sent[2]?.body === "empty=", "A field for the client address is left out when the address is not known.");
let pulled = 0;
const endless = new ReadableStream({ pull: (controller) => { pulled++; controller.enqueue(new TextEncoder().encode("x".repeat(16_384))); } }, { highWaterMark: 0 });
const cut = await performHostCall({ call: "postJson", url: literal("https://x.example/"), json: "{}" }, { ...host, fetch: async () => new Response(endless) });
check(cut.body.length === 65_536 && pulled <= 5, "A response without an end is read only up to the limit.");
check((await performHostCall({ call: "remember", key: "k", note: "n", seconds: 60 }, host)).outcome === "failed", "A note that cannot be kept is reported as a failure.");
check((await performHostCall({ call: "recall", key: "k" }, host)).body === undefined, "A missing note has no body.");
check((await performHostCall({ call: "postJson", url: literal("https://x.example/"), json: "{}" }, { ...host, fetch: async () => { throw new Error("down"); } })).outcome === "failed", "A request without a response is reported as a failure.");

const ran = [];
const stored = [];
const started = [];
const bound = {
  ...host,
  bearerToken: "let-me-in",
  startTask: (path) => void started.push(path),
  fetch: async (resource, init) => new Response(`${resource} ${init.method} ${init.headers.accept}`),
  variables: {
    KEY: "let-me-in",
    LIBRARY: {
      prepare: (sql) => ({ bind: (...parameters) => ({ sql, parameters }) }),
      batch: async (statements) => {
        ran.push(statements);
        return statements.map(({ sql }) => (sql.startsWith("SELECT") ? { results: [{ n: 1 }] } : {}));
      },
    },
    MODEL: { run: async (model, input) => ({ response: `${model} ${input.prompt}` }) },
    FILES: { put: async (key, content, options) => void stored.push([key, new TextDecoder().decode(content), options.httpMetadata.contentType]) },
  },
};
const statements = [{ sql: "INSERT INTO t VALUES (?, ?)", parameters: ["a", null] }, { sql: "SELECT COUNT(*) AS n FROM t", parameters: [] }];
const rows = await performHostCall({ call: "database", database: "LIBRARY", statements }, bound);
check(rows.outcome === "completed" && rows.body === '[[],[{"n":1}]]', `A database call answers with the rows of each statement, got ${JSON.stringify(rows)}.`);
check(ran.length === 1 && JSON.stringify(ran[0][0]) === '{"sql":"INSERT INTO t VALUES (?, ?)","parameters":["a",null]}', "The statements of a database call run as one batch, with their values bound.");
for (const database of ["MISSING", "KEY", "toString"]) {
  check((await performHostCall({ call: "database", database, statements }, bound)).outcome === "unconfigured", `A database call to ${database}, which is no database, is reported as unconfigured.`);
}
check((await performHostCall({ call: "database", database: "LIBRARY", statements }, { ...bound, variables: { LIBRARY: { prepare: bound.variables.LIBRARY.prepare, batch: async () => { throw new Error("down"); } } } })).outcome === "failed", "A database that fails is reported as a failure.");

const token = (text, expected) => performHostCall({ call: "match", text, expected }, bound);
check((await token({ bearerToken: true }, { variable: "KEY" })).outcome === "completed", "The bearer token matches the secret it equals.");
check((await token(literal("let-me-in "), { variable: "KEY" })).outcome === "failed", "A text does not match a secret it differs from.");
check((await token({ bearerToken: true }, { variable: "UNSET" })).outcome === "unconfigured", "Matching against a secret that is not configured is reported as unconfigured.");
check((await performHostCall({ call: "match", text: { bearerToken: true }, expected: literal("") }, { ...bound, bearerToken: "" })).outcome === "failed", "A missing token matches nothing, not even an empty text.");

const fetched = await performHostCall({ call: "get", url: literal("https://books.example/find"), query: [{ name: "q", value: literal("a b") }], accept: "application/json" }, bound);
check(fetched.status === 200 && fetched.body === "https://books.example/find?q=a+b GET application/json", `A get call sends its query and what it accepts, got ${JSON.stringify(fetched)}.`);
check((await performHostCall({ call: "get", url: literal("https://books.example/"), query: [] }, { ...bound, fetch: async () => new Response("x".repeat(4 * 1024 * 1024 + 1)) })).outcome === "failed", "A fetched document that is too long fails instead of being cut.");

const answered = await performHostCall({ call: "runModel", service: "MODEL", model: "some-model", input: '{"prompt":"p"}' }, bound);
check(answered.body === '{"response":"some-model p"}', `A model call answers with the output of the model as JSON, got ${JSON.stringify(answered)}.`);
check((await performHostCall({ call: "runModel", service: "FILES", model: "m", input: "{}" }, bound)).outcome === "unconfigured", "A model call to something that runs no models is reported as unconfigured.");

const put = await performHostCall({ call: "putObject", bucket: "FILES", key: "a.txt", contentType: "text/plain", content: btoa("hi") }, bound);
check(put.outcome === "completed" && JSON.stringify(stored) === '[["a.txt","hi","text/plain"]]', "An object is stored with its bytes and its content type.");

check((await performHostCall({ call: "startTask", path: "/tasks/a/" }, bound)).outcome === "completed" && started[0] === "/tasks/a/", "A task is started where the host can start one.");
check((await performHostCall({ call: "startTask", path: "/tasks/a/" }, host)).outcome === "failed", "A task cannot be started from a task.");

const ranTasks = [];
const queue = createTaskQueue((path) => void ranTasks.push(path));
check((await performHostCall({ call: "startTask", path: "/tasks/b/" }, { ...host, startTask: queue.start })).outcome === "completed" && ranTasks.length === 0, "A started task does not run while its handler may still await host calls.");
queue.start("/tasks/c/");
queue.release();
check(JSON.stringify(ranTasks) === '["/tasks/b/","/tasks/c/"]', "The tasks a handler started run in order once the handler has finished.");
queue.release();
check(ranTasks.length === 2, "Tasks run once.");

const noteUrls = new Set();
globalThis.caches.open = async () => ({ match: async (request) => void noteUrls.add(request.url), put: async () => {} });
for (const key of [".", "..", "a/b", "a%2Fb", "a b", ""]) {
  await performHostCall({ call: "recall", key }, { notes: await openNotes() });
}
check(noteUrls.size === 6, `Different note keys are kept apart: ${[...noteUrls].join(" ")}`);
globalThis.caches.open = async () => cache;

const redirect = answerResponse({ status: 302, location: "/form/" });
check(redirect.status === 302 && redirect.headers.get("location") === "/form/" && redirect.headers.get("cache-control") === "no-store", "An answer can send the browser elsewhere, and is not stored.");
const text = answerResponse({ status: 422, contentType: "text/plain; charset=utf-8", body: "no" });
check(text.status === 422 && text.headers.get("content-type") === "text/plain; charset=utf-8" && await text.text() === "no", "An answer can be text with a status.");
check(answerResponse({ status: 204, body: "" }).body === null, "An answer with a status that allows no body has none.");

const submissions = [
  { path: "/form/", now: "2026-01-02T03:04:05Z", fields: [["name", ""]], results: [] },
  { path: "/form/", now: "2026-01-02T03:04:05Z", fields: [["name", "Aoi"]], results: [] },
  { path: "/form/", now: "2026-01-02T03:04:05Z", fields: [["name", "Aoi"]], results: [{ outcome: "completed", body: "2026-01-02T03:00:00.0000000+00:00" }] },
  { path: "/form/", now: "2026-01-02T03:04:05Z", fields: [["name", "Aoi"]], results: [{ outcome: "completed", body: "2026-01-02T03:00:00.0000000+00:00" }, { outcome: "failed" }] },
  { path: "/no-such-form/", now: "2026-01-02T03:04:05Z", fields: [], results: [] },
];
const { createRenderer } = await import("../site/worker/lib/renderer.js");
const renderer = createRenderer(new WebAssembly.Module(readFileSync(join(root, "site/worker/swibo-ssg-docs-edge.wasm"))), readFileSync(siteDataFile));
const scratch = mkdtempSync(join(tmpdir(), "swibo-ssg-forms-"));
const statuses = [];
submissions.forEach((submission, index) => {
  let edge = renderer.submit({ id: index, path: submission.path, now: submission.now, fields: submission.fields });
  for (const result of submission.results) {
    edge = renderer.resume(index, result);
  }
  const expected = submitWithBuildProgram(submission, join(scratch, `${index}.json`));
  statuses.push(edge.status);
  check(edge.status === expected.status && Buffer.compare(Buffer.from(edge.body), expected.body) === 0,
    `Submission ${index} is answered differently by the module (status ${edge.status}, ${edge.body.length} bytes) and the build program (status ${expected.status}, ${expected.body.length} bytes).`);
});
check(JSON.stringify(statuses) === "[0,3,3,0,1]", `The submissions were answered with the statuses ${JSON.stringify(statuses)}.`);

if (failures.length > 0) {
  failures.forEach((failure) => console.error(failure));
  process.exit(1);
}

console.log(`Forms: the Worker script answers submissions, and ${submissions.length} submissions are answered identically on both hosts.`);

function submitWithBuildProgram(submission, file) {
  writeFileSync(file, JSON.stringify(submission));
  const args = ["run", "--project", join(root, "site"), "--configuration", "Release", "--no-build", "--", "replay", file];
  try {
    return { status: 0, body: execFileSync(findDotnet(), args, { cwd: root, maxBuffer: 64 * 1024 * 1024, stdio: ["ignore", "pipe", "inherit"] }) };
  } catch (error) {
    if (typeof error.status !== "number") {
      throw error;
    }
    return { status: error.status, body: error.stdout };
  }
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
