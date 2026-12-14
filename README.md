# swibo-ssg

English | [日本語](README.ja.md)

A static site generator that renders pages with Razor components.

The same rendering core is meant to run in two places:

- on regular .NET at build time, to generate every page as a static file
- as WebAssembly at the edge, to regenerate a single page on demand

**Status: early design stage. There is no usable release yet, and everything may change.**

## Please reimplement rather than depend on this

This repository is an experimental implementation. It is not supported under any circumstances: there are no releases to rely on, no compatibility promises, and no commitment to fix anything.

Instead of using it directly, you are encouraged to read it as a reference and write your own implementation.

If this project informed your work, it would be appreciated if you listed it among your own references, for example in a `REFERENCES.md` like [the one here](REFERENCES.md). This is a request, not a condition of the license.

## Use of AI

Most of the code and documentation in this repository is written by AI coding agents, directed and reviewed by the human maintainer.

- Commits written with an agent's help carry an `Assisted-by:` trailer naming the agent and model.
- Agents work under the rules in [AGENTS.md](AGENTS.md). In particular, other implementations are handled clean-room: the agent that reads another project's source does not write the corresponding code here.
- Review by the maintainer does not mean every line has been verified by hand. Treat the code accordingly.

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
