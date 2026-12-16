/** How many host calls one request may ask for before it is treated as a failure, unless the site sets another limit. */
export const MAX_HOST_CALLS = 8;

const MAX_FORM_FIELDS = 64;
const MAX_RESULT_CHARACTERS = 64 * 1024;
// A response that is fetched to be read as a whole, or rows from a database, cut short would be useless. Longer ones fail instead.
const MAX_DOCUMENT_CHARACTERS = 4 * 1024 * 1024;
const HOST_REQUEST_TIMEOUT_MILLISECONDS = 10_000;
const FORM_CONTENT_TYPES = ["application/x-www-form-urlencoded", "multipart/form-data"];

/**
 * Reads the text fields of a submitted form, refusing bodies that are not a form or are too large.
 * Files are dropped. The body is read with a limit, so that a body of unknown length cannot fill the memory.
 *
 * @param {Request} request
 * @param {number} maxBytes
 * @returns {Promise<{ fields: [string, string][] } | { refusal: number }>} The fields, or the HTTP status to refuse with.
 */
export async function readFormFields(request, maxBytes) {
  const contentType = request.headers.get("content-type") ?? "";
  const mediaType = contentType.split(";")[0].trim().toLowerCase();
  if (!FORM_CONTENT_TYPES.includes(mediaType)) {
    return { refusal: 415 };
  }

  const body = await readLimited(request, maxBytes);
  if (body === null) {
    return { refusal: 413 };
  }

  let form;
  try {
    form = await new Response(body, { headers: { "content-type": contentType } }).formData();
  } catch {
    return { refusal: 400 };
  }

  const fields = [...form].filter(([, value]) => typeof value === "string");
  return fields.length > MAX_FORM_FIELDS ? { refusal: 413 } : { fields };
}

/**
 * Reads a body sent as JSON, refusing bodies that are not JSON or are too large.
 *
 * @param {Request} request
 * @param {number} maxBytes
 * @returns {Promise<{ json: string } | { refusal: number }>} The JSON text, or the HTTP status to refuse with.
 */
export async function readJsonBody(request, maxBytes) {
  const body = await readLimited(request, maxBytes);
  if (body === null) {
    return { refusal: 413 };
  }

  try {
    const json = new TextDecoder("utf-8", { fatal: true }).decode(body);
    JSON.parse(json);
    return { json };
  } catch {
    return { refusal: 400 };
  }
}

/**
 * Whether a request says that its body is JSON.
 *
 * @param {Request} request
 */
export function hasJsonBody(request) {
  return (request.headers.get("content-type") ?? "").split(";")[0].trim().toLowerCase() === "application/json";
}

async function readLimited(request, maxBytes) {
  if (Number(request.headers.get("content-length")) > maxBytes) {
    return null;
  }
  if (request.body === null) {
    return new Uint8Array(0);
  }

  const chunks = [];
  let length = 0;
  const reader = request.body.getReader();
  for (;;) {
    const { done, value } = await reader.read();
    if (done) {
      break;
    }
    length += value.length;
    if (length > maxBytes) {
      await reader.cancel();
      return null;
    }
    chunks.push(value);
  }

  const body = new Uint8Array(length);
  let offset = 0;
  for (const chunk of chunks) {
    body.set(chunk, offset);
    offset += chunk.length;
  }
  return body;
}

/**
 * Performs one host call that the rendering module asked for, and reports what came of it.
 * Variables are filled in here, so their values never enter the module. This never throws.
 *
 * @param {object} call The call, as the module describes it.
 * @param {object} host
 * @param {Record<string, unknown>} host.variables The variables, secrets and bindings configured on the host.
 * @param {string} host.clientAddress The address of the client, or an empty string when it is not known.
 * @param {string} [host.bearerToken] The bearer token of the request, or an empty string when it has none.
 * @param {typeof fetch} host.fetch
 * @param {{ recall: (key: string) => Promise<string | null>, remember: (key: string, note: string, seconds: number) => Promise<void> }} host.notes
 * @param {(path: string) => void} [host.startTask] Runs a task of the site later. Missing where tasks cannot be started.
 * @returns {Promise<{ outcome: "completed" | "unconfigured" | "failed", status?: number, body?: string }>}
 */
export async function performHostCall(call, host) {
  try {
    switch (call.call) {
      case "postForm": {
        const fields = call.fields
          .map(({ name, value }) => [name, resolveText(value, host)])
          .filter(([, value], index) => !(call.fields[index].value.clientAddress && value === ""));
        return await post(call.url, "application/x-www-form-urlencoded", () => new URLSearchParams(fields).toString(), fields.map(([, value]) => value), host);
      }
      case "postJson":
        return await post(call.url, "application/json", () => call.json, [], host);
      case "get":
        return await get(call, host);
      case "database":
        return await runStatements(call, host);
      case "match":
        return await match(call, host);
      case "runModel": {
        const service = binding(host, call.service);
        if (typeof service?.run !== "function") {
          return { outcome: "unconfigured" };
        }
        return documentResult(JSON.stringify(await service.run(call.model, JSON.parse(call.input))));
      }
      case "putObject": {
        const bucket = binding(host, call.bucket);
        if (typeof bucket?.put !== "function") {
          return { outcome: "unconfigured" };
        }
        const content = Uint8Array.from(atob(call.content), (character) => character.charCodeAt(0));
        await bucket.put(call.key, content, { httpMetadata: { contentType: call.contentType } });
        return { outcome: "completed" };
      }
      case "startTask":
        if (host.startTask === undefined) {
          return { outcome: "failed" };
        }
        host.startTask(call.path);
        return { outcome: "completed" };
      case "recall": {
        const note = await host.notes.recall(call.key);
        return note === null ? { outcome: "completed" } : { outcome: "completed", body: note };
      }
      case "remember":
        await host.notes.remember(call.key, call.note, call.seconds);
        return { outcome: "completed" };
      default:
        return { outcome: "failed" };
    }
  } catch {
    return { outcome: "failed" };
  }
}

async function post(urlText, contentType, body, otherTexts, host) {
  const url = resolveText(urlText, host);
  if (url === null || otherTexts.includes(null)) {
    return { outcome: "unconfigured" };
  }

  const response = await host.fetch(url, {
    method: "POST",
    headers: { "content-type": contentType },
    body: body(),
    signal: AbortSignal.timeout(HOST_REQUEST_TIMEOUT_MILLISECONDS),
  });
  return { outcome: "completed", status: response.status, body: await readTextLimited(response, MAX_RESULT_CHARACTERS) };
}

async function get(call, host) {
  const url = resolveText(call.url, host);
  const query = call.query.map(({ name, value }) => [name, resolveText(value, host)]);
  if (url === null || query.some(([, value]) => value === null)) {
    return { outcome: "unconfigured" };
  }

  const target = new URL(url);
  for (const [name, value] of query) {
    target.searchParams.append(name, value);
  }
  const response = await host.fetch(target.toString(), {
    method: "GET",
    headers: call.accept === undefined ? {} : { accept: call.accept },
    signal: AbortSignal.timeout(HOST_REQUEST_TIMEOUT_MILLISECONDS),
  });
  const body = await readTextLimited(response, MAX_DOCUMENT_CHARACTERS + 1);
  return body.length > MAX_DOCUMENT_CHARACTERS ? { outcome: "failed" } : { outcome: "completed", status: response.status, body };
}

/**
 * Runs the statements of a database call as one batch: all of them, or none.
 */
async function runStatements(call, host) {
  const database = binding(host, call.database);
  if (typeof database?.prepare !== "function") {
    return { outcome: "unconfigured" };
  }

  const statements = call.statements.map(({ sql, parameters }) => database.prepare(sql).bind(...parameters));
  const results = await database.batch(statements);
  return documentResult(JSON.stringify(results.map((result) => result.results ?? [])));
}

/**
 * Tells whether two texts are the same, in a time that does not depend on where they differ.
 * Both are hashed first, so the comparison also does not depend on their lengths.
 */
async function match(call, host) {
  const expected = resolveText(call.expected, host);
  if (expected === null) {
    return { outcome: "unconfigured" };
  }

  const text = resolveText(call.text, host);
  if (text === null || text === "" || expected === "") {
    return { outcome: "failed" };
  }

  const encoder = new TextEncoder();
  const [left, right] = await Promise.all([text, expected].map(async (value) => new Uint8Array(await crypto.subtle.digest("SHA-256", encoder.encode(value)))));
  let difference = 0;
  for (let index = 0; index < left.length; index++) {
    difference |= left[index] ^ right[index];
  }
  return { outcome: difference === 0 ? "completed" : "failed" };
}

function documentResult(body) {
  return body.length > MAX_DOCUMENT_CHARACTERS ? { outcome: "failed" } : { outcome: "completed", body };
}

/**
 * @returns {any} What is configured on the host under a name, or undefined. Names inherited from Object are not configured.
 */
function binding(host, name) {
  return Object.hasOwn(host.variables, name) ? host.variables[name] : undefined;
}

/**
 * Reads the start of a response as text and drops the rest unread, so that a long response cannot fill the memory.
 */
async function readTextLimited(response, maxCharacters) {
  if (response.body === null) {
    return "";
  }

  const reader = response.body.getReader();
  const decoder = new TextDecoder();
  let text = "";
  for (;;) {
    const { done, value } = await reader.read();
    if (done) {
      return (text + decoder.decode()).slice(0, maxCharacters);
    }
    text += decoder.decode(value, { stream: true });
    if (text.length >= maxCharacters) {
      await reader.cancel();
      return text.slice(0, maxCharacters);
    }
  }
}

/**
 * @returns {string | null} The text, or null when it names a variable that is not configured.
 */
function resolveText(text, host) {
  if (typeof text.literal === "string") {
    return text.literal;
  }
  if (typeof text.variable === "string") {
    const value = Object.hasOwn(host.variables, text.variable) ? host.variables[text.variable] : undefined;
    return typeof value === "string" && value !== "" ? value : null;
  }
  if (text.bearerToken) {
    return host.bearerToken ?? "";
  }
  return host.clientAddress;
}

/**
 * Holds the tasks a handler starts until the handler has finished, so that no task runs beside the handler that started it.
 *
 * @param {(path: string) => void} run Runs one task.
 * @returns {{ start: (path: string) => void, release: () => void }} `start` notes a task; `release` runs the noted ones, and from then on every task at once.
 */
export function createTaskQueue(run) {
  let waiting = [];
  return {
    start: (path) => (waiting === null ? run(path) : void waiting.push(path)),
    release: () => {
      const noted = waiting ?? [];
      waiting = null;
      noted.forEach(run);
    },
  };
}

/**
 * An answer that is not a page: a redirect, text, JSON or a bare status.
 *
 * @param {{ status: number, contentType?: string, location?: string, body?: string }} answer
 */
export function answerResponse(answer) {
  const headers = { "cache-control": "no-store" };
  if (answer.contentType !== undefined) {
    headers["content-type"] = answer.contentType;
  }
  if (answer.location !== undefined) {
    headers.location = answer.location;
  }
  const hasBody = answer.body !== undefined && ![204, 205, 304].includes(answer.status);
  return new Response(hasBody ? answer.body : null, { status: answer.status, headers });
}
