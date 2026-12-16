/**
 * The WASI 0.2 functions that the .NET runtime inside the module imports, written against the
 * core-module form of each function (the canonical ABI lowering of its WIT signature).
 *
 * What startup, rendering and logging need is implemented. Everything else traps and names the import.
 */

const STDOUT = 1;
const STDERR = 2;
const WRITABLE_BYTES = 65536n;

/**
 * Builds the import object for a module, covering every function import the module declares.
 *
 * @param {WebAssembly.Module} module
 * @param {() => WebAssembly.Exports} getExports Returns the exports of the instance, once it exists.
 * @param {{ out: (line: string) => void, error: (line: string) => void }} log Receives what the module writes to stdout and stderr.
 */
export function createWasiImports(module, getExports, log) {
  const view = () => new DataView(getExports().memory.buffer);
  const bytes = (pointer, length) => new Uint8Array(getExports().memory.buffer, pointer, length);
  const writeEmptyList = (result) => {
    view().setUint32(result, 0, true);
    view().setUint32(result + 4, 0, true);
  };
  const writeNone = (result) => view().setUint8(result, 0);
  const writeOk = (result) => view().setUint8(result, 0);
  const dropHandle = () => {};
  const decoder = new TextDecoder();
  const fillPredictableBytes = createPredictableBytes();

  const implemented = {
    "wasi:cli/environment": {
      "get-environment": writeEmptyList,
    },
    "wasi:cli/exit": {
      exit: (status) => {
        throw new Error(`The module exited (${status === 0 ? "ok" : "error"}).`);
      },
      "exit-with-code": (code) => {
        throw new Error(`The module exited with code ${code}.`);
      },
    },
    "wasi:cli/stdin": { "get-stdin": () => 0 },
    "wasi:cli/stdout": { "get-stdout": () => STDOUT },
    "wasi:cli/stderr": { "get-stderr": () => STDERR },
    "wasi:cli/terminal-stdin": { "get-terminal-stdin": writeNone },
    "wasi:cli/terminal-stdout": { "get-terminal-stdout": writeNone },
    "wasi:cli/terminal-stderr": { "get-terminal-stderr": writeNone },
    "wasi:cli/terminal-input": { "[resource-drop]terminal-input": dropHandle },
    "wasi:cli/terminal-output": { "[resource-drop]terminal-output": dropHandle },
    "wasi:clocks/monotonic-clock": {
      now: () => BigInt(Date.now()) * 1_000_000n,
    },
    "wasi:clocks/wall-clock": {
      now: (result) => {
        const milliseconds = Date.now();
        view().setBigUint64(result, BigInt(Math.floor(milliseconds / 1000)), true);
        view().setUint32(result + 8, (milliseconds % 1000) * 1_000_000, true);
      },
    },
    "wasi:filesystem/preopens": {
      "get-directories": writeEmptyList,
    },
    "wasi:filesystem/types": { "[resource-drop]descriptor": dropHandle },
    "wasi:io/error": { "[resource-drop]error": dropHandle },
    "wasi:io/poll": { "[resource-drop]pollable": dropHandle },
    "wasi:io/streams": {
      "[resource-drop]input-stream": dropHandle,
      "[resource-drop]output-stream": dropHandle,
      "[method]output-stream.check-write": (stream, result) => {
        writeOk(result);
        view().setBigUint64(result + 8, WRITABLE_BYTES, true);
      },
      "[method]output-stream.write": (stream, pointer, length, result) => {
        const text = decoder.decode(bytes(pointer, length)).replace(/\n$/, "");
        (stream === STDERR ? log.error : log.out)(text);
        writeOk(result);
      },
      "[method]output-stream.blocking-flush": (stream, result) => writeOk(result),
    },
    "wasi:random/random": {
      "get-random-bytes": (length, result) => {
        const count = Number(length);
        const pointer = getExports().cabi_realloc(0, 0, 1, count);
        fillPredictableBytes(bytes(pointer, count));
        view().setUint32(result, pointer, true);
        view().setUint32(result + 4, count, true);
      },
    },
  };

  const imports = {};
  for (const { module: versioned, name, kind } of WebAssembly.Module.imports(module)) {
    if (kind !== "function") {
      throw new Error(`The module imports ${kind} '${versioned}#${name}', which this host does not provide.`);
    }

    const unversioned = versioned.replace(/@[^@]*$/, "");
    imports[versioned] ??= {};
    imports[versioned][name] = implemented[unversioned]?.[name] ?? (() => {
      throw new Error(`The module called '${versioned}#${name}', which this host does not provide.`);
    });
  }

  return imports;
}

/**
 * Fills the buffer with a fixed pseudo-random sequence. These bytes are predictable and must never back a secret.
 *
 * The runtime asks for random bytes while it starts, to seed its hash codes. The host runs startup in a phase
 * where real random values are not available, and a rendered page is a function of its inputs alone,
 * so the module has no use for entropy.
 */
function createPredictableBytes() {
  let state = 0x9e3779b9;
  return (target) => {
    for (let index = 0; index < target.length; index++) {
      state ^= state << 13;
      state ^= state >>> 17;
      state ^= state << 5;
      target[index] = state & 0xff;
    }
  };
}
