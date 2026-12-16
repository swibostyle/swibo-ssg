/** How many host calls one submission may ask for before it is treated as a failure. */
export const MAX_HOST_CALLS = 8;

const MAX_FORM_FIELDS = 64;
const MAX_RESULT_CHARACTERS = 64 * 1024;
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
 * @param {Record<string, unknown>} host.variables The variables and secrets configured on the host.
 * @param {string} host.clientAddress The address of the client, or an empty string when it is not known.
 * @param {typeof fetch} host.fetch
 * @param {{ recall: (key: string) => Promise<string | null>, remember: (key: string, note: string, seconds: number) => Promise<void> }} host.notes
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
  return host.clientAddress;
}

/**
 * The answer of a form that is not a page: a redirect, text, JSON or a bare status.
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
