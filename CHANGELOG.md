# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [semantic versioning](https://semver.org/).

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
