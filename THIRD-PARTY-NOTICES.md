# Third-party notices

This file lists code and packages that ship as part of this project, with their licenses.

Material that was only consulted during design, and is not included in the project, belongs in [REFERENCES.md](REFERENCES.md) instead.

## Shipped with the library

| Component | Version | License | Used for |
| --- | --- | --- | --- |
| [Markdig](https://github.com/xoofx/markdig) | 1.6.0 | BSD-2-Clause | Converting Markdown to HTML |
| [Microsoft.AspNetCore.Components.Web](https://github.com/dotnet/aspnetcore) | 10.0.16 | MIT | Rendering Razor components to HTML |
| [Microsoft.Extensions.DependencyInjection](https://github.com/dotnet/runtime) | 10.0.16 | MIT | Providing services to components |

## Used only to build and test

| Component | Version | License | Used for |
| --- | --- | --- | --- |
| [Microsoft.NET.Test.Sdk](https://github.com/microsoft/vstest) | 18.13.0 | MIT | Running tests |
| [xunit](https://github.com/xunit/xunit) | 2.9.3 | Apache-2.0 | Writing tests |
| [xunit.runner.visualstudio](https://github.com/xunit/visualstudio.xunit) | 4.0.2 | Apache-2.0 | Running tests |

## Linked into the edge module

The WebAssembly module of the edge host is a build output and is not stored in this repository. Building it links these in.

| Component | Version | License | Used for |
| --- | --- | --- | --- |
| [.NET runtime for Native AOT](https://github.com/dotnet/runtime) (`Microsoft.DotNet.ILCompiler`, `Microsoft.NETCore.App.Runtime.NativeAOT.wasi-wasm`) | 12.0.0-alpha.1.26610.110 | MIT | Compiling the rendering core to WebAssembly, and the runtime inside the module |
| [wasi-libc](https://github.com/WebAssembly/wasi-libc), from [WASI SDK](https://github.com/WebAssembly/wasi-sdk) | WASI SDK 34 | Apache-2.0 WITH LLVM-exception, Apache-2.0 or MIT; parts under MIT, BSD and CC0 | The C library the runtime is linked against |
