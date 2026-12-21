# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [semantic versioning](https://semver.org/).

## [0.0.0.N]  (N = CI build number)

### Added

- Blazor components and services for small language models that run in the browser: Chrome's built-in model (Prompt API),
  WebLLM, Transformers.js, LiteRT-LM, wllama and WebNN.
- OpenAI-compatible endpoints as an additional model source.
- Text-based tool calling with a built-in `current_time` tool.
- `AddBrowserModels` registration with memory budgeting and runtime switches.
- NuGet packaging with a symbol package, and a GitHub Actions workflow that publishes on each push to `main`.
- `BrowserAiSection`: an error boundary around each `BrowserAiPanel` section, so one failing section leaves the others working.
- `THIRD-PARTY-NOTICES.md` and `licenses/`: the licences of the runtimes and models the library uses, packed with the package.
- `ThreadSafetyTests`: regression tests for endpoint refresh during removal, and for duplicate tool names.

### Changed

- The Transformers.js and LiteRT-LM modules are pinned to exact versions (4.3.2 and 0.21.0). They were a major-only pin and an
  unpinned name. Not yet run in a browser.

### Fixed

- Shared state is thread-safe: the loaded-model list and current model, the endpoint list, the chat history, and the JS module
  import. The endpoint refresh no longer fails when an endpoint is removed while it runs.

- Build warnings BL0012 and BL0016 (the build has no warnings).
- A cancelled OpenAI-compatible endpoint add no longer leaves a half-listed endpoint.
- An endpoint removed during a model load reports a `BrowserModelUnavailableException` rather than an unhandled exception.
- Unloading attempts every loaded slot, even after one fails, and `DisposeAsync` always releases its gate.
- Malformed endpoint replies are reported as format errors.
- The model picker shows an unexpected load failure instead of throwing it.
