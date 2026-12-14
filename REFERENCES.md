# References

Specifications, documentation, and other projects consulted while designing this project.

Nothing listed here is included in the repository. Components that ship with the project are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## How entries are recorded

Each entry states what it is, where it was read (with the commit or date), its license, and what was learned from it.
For other implementations, only the design side reads the source. See the clean-room rules in [AGENTS.md](AGENTS.md).

## Specifications and official documentation

Anyone working on this project may read these.

| Source | Read on | What was learned |
| --- | --- | --- |
| [Render Razor components outside of ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/blazor/components/render-components-outside-of-aspnetcore) (Microsoft Learn) | 2026-12-14 | Razor components can be rendered to an HTML string without an ASP.NET Core host. |
| [Cloudflare Workers: limits](https://developers.cloudflare.com/workers/platform/limits/) | 2026-12-14 | Size, startup time, memory, and CPU limits that the edge host must fit in. |
| [Cloudflare Workers: static assets routing](https://developers.cloudflare.com/workers/static-assets/routing/single-page-application/) | 2026-12-14 | The order in which a request is matched against static files and the Worker script. |
| [dotnet/runtime#134781](https://github.com/dotnet/runtime/pull/134781) | 2026-12-14 | Native AOT for WebAssembly targets is being built in the main .NET runtime. |

## Other implementations

Only the design side may read the source of these.

| Project | Read at | License | What was learned |
| --- | --- | --- | --- |
| [SharpFlare](https://github.com/sebastienros/SharpFlare) | commit `243e8bf`, 2026-12-14 | MIT | That a Native AOT WebAssembly module built as a WASI reactor can run inside a Worker, which build properties that takes, and which WASI imports the .NET runtime asks for at startup. |
