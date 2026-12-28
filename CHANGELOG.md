# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [semantic versioning](https://semver.org/).

## Unreleased

### Added

- MCP server support. `IMcpServers` connects to Model Context Protocol servers over Streamable HTTP (protocol 2025-06-18),
  lists their tools and offers them to the chat as `IBrowserTool`s next to the model's own tools. The tool names are the server's
  name and the tool's name, made unique and limited to letters, digits and underscores. A server's API key is kept in memory for
  the session only, and an address with a user name, query or fragment is refused. Tool results are cut at 8000 characters.
- `McpServers` component, shown under the endpoint list in `BrowserAiPanel`, lists the servers and their tools, and adds or removes one.
- Several models run at the same time. `LoadAlongsideAsync` keeps the models already loaded, from any runtime or endpoint.
  `GetMemoryUsageAsync()` sums the declared memory of the loaded models against the budget, and reports how many models are
  not counted. `LoadedChanged` is raised whenever the loaded set changes.
- The picker has "Add alongside", "Load alone" and "Unload" per model, and a line with the memory in use.
- The chat has a chooser for the loaded models. The current model stays the default.
- `BrowserCompare` (the "Ask several models" section) sends one message to every loaded model at once and shows each answer.

### Changed

- Loading a model alongside others is refused when it is already loaded. Before, a second copy was loaded and used memory twice.
- The memory budget applies to all loaded models together. Before, the picker described it as the budget for one model.

### Fixed

- A model the browser fails to unload stays tracked by `BrowserModelService`, so its memory is not forgotten. Before, it was
  dropped from the list while the browser still held it, and could not be retried.
- A model whose load fails releases the slot the failed load used. Before, only a cancelled load did.
- `CurrentChanged` is raised when a load or `UnloadAsync()` releases the current model and then fails. Before, the current
  model was cleared without telling subscribers. A failed unload leaves the current model in place.
- `OpenAiEndpointRegistry.RefreshAsync` raises `Changed`, so the pickers show the refreshed model lists.
- An endpoint address with a user name or password is refused, so the password is not kept in the endpoint list.
- The tool name in a `<tool_result>` attribute is escaped. A name from the model could otherwise break the block.
- wllama models failed to load: the worker imported `https://esm.run/@wllama/wllama@3.6.1`, which is 404 on esm.run, and an
  `esm/wasm-from-cdn.js` file the package does not ship. The worker now imports `esm/index.js` from esm.run and loads the
  WebAssembly file from `cdn.jsdelivr.net`, both at the same pinned version. Hosts with a strict CSP must allow that host.
  Verified in Chrome: the model loads and answers.
- A `tool_result` tag in a tool's output is escaped, so the output cannot close its block early or open a fake one. The rest
  of the output is unchanged.
- `BrowserModelInstance` releases its cancel registration before it lets the next generation start. Before, a cancel that
  arrived in that gap could interrupt the following caller's answer.
- An endpoint base URL with a query string or a fragment is refused. `/models` and `/chat/completions` are appended to the
  address, so a `?key=...` would have ended up in the wrong place.
- `AddBrowserModels` refuses a `MemoryBudgetFraction` of NaN, which the old range check let through, and refuses a
  non-positive or non-finite `AssumedDeviceMemoryGb`.
- The WebNN device search runs once per page. Before, every probe opened up to three WebNN contexts.
- `BrowserChatSession` copies its tool list, so a later change to the caller's list cannot make the tool index and the
  instructions disagree. A negative `maxToolSteps` is refused.
- The NuGet build wrote English messages with the current culture, so numbers changed with the machine's settings (`5'000`). They use the invariant culture now.
- An endpoint model's runtime is matched whole, not sliced from its id.
- A tool call with an empty name is refused as a call with no name.

## [0.0.0.N]  (N = CI build number)

### Added

- `BrowserBestModel`: a card showing the best model this device can run, by name, with its runtime, its type and the reason,
  and a "Load this model" button with progress. It reads the recommendation from `GetRecommendationAsync`, so the selector does
  the ranking.
- `BrowserDeviceCapabilities`: shows what the browser can do here: the browser, device memory and the budget per model, the
  CPU, GPU, NPU and TPU, the Prompt API, WebGPU and WebNN, and the models that can run. Each feature is a tile with a status
  word (Available, Missing, Download needed, Not exposed or Unknown), so colour is never the only signal. The runtime list is
  left to the picker. `BrowserDeviceReport` builds the view from the service's answers, so it is tested without a browser.
- The stylesheet takes its colours from `--bm-*` tokens on `:root`, so a host can restyle the library, and it follows the
  visitor's dark-mode setting. Keyboard focus is visible on every button and input.
- Both components are sections of `BrowserAiPanel`.
- A `Type` (instruct or reasoning) and an AI `Score` (0 to 100) on each catalog model. The scores are editorial estimates for ranking,
  not measured benchmarks.
- A model selector: `GetRecommendationAsync` picks the best runnable model for the device. It ranks by score, adds a bonus for
  GPU, NPU or built-in accelerators, and takes a penalty for CPU-only, experimental WebNN and memory-tight models. The picker shows
  the recommendation with a "Load recommended" button.
- `GetHardwareAsync` and `BrowserHardwareProfile`: the browser, CPU cores, WebGPU adapter, NPU (WebNN's `npu` device, probed by
  opening a context) and Chrome's built-in model. No browser exposes a TPU to a web page, so a TPU is not detected.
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
