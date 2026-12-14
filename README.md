# swibo-ssg

A static site generator that renders pages with Razor components.

The same rendering core is meant to run in two places:

- on regular .NET at build time, to generate every page as a static file
- as WebAssembly at the edge, to regenerate a single page on demand

**Status: early design stage. There is no usable release yet, and everything may change.**

## Contributing

Issues are welcome, but a response is not guaranteed. Code pull requests are not accepted.
See [CONTRIBUTING.md](CONTRIBUTING.md) for the details and the reasons.

## Documents

| File | Purpose |
| --- | --- |
| [AGENTS.md](AGENTS.md) | Working rules for coding agents and humans (in Japanese) |
| [CONTRIBUTING.md](CONTRIBUTING.md) | How issues and outside code are handled |
| [REFERENCES.md](REFERENCES.md) | Specifications and other projects consulted during design |
| [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) | Licenses of code and packages that ship with this project |
| [SECURITY.md](SECURITY.md) | How to report a vulnerability |

## License

[MIT](LICENSE)
