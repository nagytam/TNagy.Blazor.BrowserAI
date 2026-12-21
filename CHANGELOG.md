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
