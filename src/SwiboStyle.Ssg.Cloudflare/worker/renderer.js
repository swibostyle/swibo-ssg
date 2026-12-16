import { createWasiImports } from "./wasi.js";

/** What the module reports for one request, matching the status codes of its exports. */
export const RenderStatus = Object.freeze({
  rendered: 0,
  noSuchPage: 1,
  failed: 2,
  hostCallWanted: 3,
  responded: 4,
});

const consoleLog = { out: (line) => console.log(line), error: (line) => console.error(line) };

/**
 * Instantiates the rendering module, starts the .NET runtime in it, and hands it the site data.
 * Works in any host that has the WebAssembly JavaScript API; nothing here is specific to one platform.
 *
 * @param {WebAssembly.Module} module The compiled module.
 * @param {Uint8Array} siteData The site data file written at build time.
 * @param {{ out: (line: string) => void, error: (line: string) => void }} [log]
 * @returns {{
 *   render: (path: string, now: Date, id?: number) => { status: number, body: Uint8Array },
 *   submit: (submission: { id: number, path: string, now: string, fields?: [string, string][], json?: string, task?: boolean }) => { status: number, body: Uint8Array },
 *   resume: (id: number, result: object) => { status: number, body: Uint8Array },
 *   memoryBytes: () => number,
 * }}
 */
export function createRenderer(module, siteData, log = consoleLog) {
  const instance = new WebAssembly.Instance(module, createWasiImports(module, () => instance.exports, log));
  const exports = instance.exports;
  const encoder = new TextEncoder();

  const call = (entry, input) => {
    const pointer = exports.swibo_ssg_allocate(input.length);
    try {
      new Uint8Array(exports.memory.buffer, pointer, input.length).set(input);
      const status = entry(pointer, input.length);
      const result = new Uint8Array(exports.memory.buffer, exports.swibo_ssg_result(), exports.swibo_ssg_result_length());
      return { status, body: result.slice() };
    } finally {
      exports.swibo_ssg_free(pointer);
    }
  };

  exports._initialize();
  const loaded = call(exports.swibo_ssg_initialize, siteData);
  if (loaded.status !== RenderStatus.rendered) {
    throw new Error(`The module rejected the site data: ${new TextDecoder().decode(loaded.body)}`);
  }

  return {
    render: (path, now, id = 0) => call(exports.swibo_ssg_render, encoder.encode(JSON.stringify({ id, path, now: formatTime(now) }))),
    submit: (submission) => call(exports.swibo_ssg_submit, encoder.encode(JSON.stringify(submission))),
    resume: (id, result) => call(exports.swibo_ssg_resume, encoder.encode(JSON.stringify({ id, result }))),
    memoryBytes: () => exports.memory.buffer.byteLength,
  };
}

/**
 * The time as the module receives it: UTC, in whole seconds.
 *
 * @param {Date} time
 */
export function formatTime(time) {
  return new Date(Math.floor(time.getTime() / 1000) * 1000).toISOString().replace(".000Z", "Z");
}
