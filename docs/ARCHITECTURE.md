# TNagy.Blazor.BrowserAI: architecture and review

## Solution layout

| Path | Role |
| --- | --- |
| `TNagy.Blazor.BrowserAI.slnx` | The solution: library and tests. |
| `Directory.Build.props` | Shared settings: target framework (net11.0), nullable, implicit usings, version, authors. |
| `Directory.Packages.props` | Central package versions. Projects reference packages without versions. |
| `TNagy.Blazor.BrowserAI/` | Razor class library (NuGet package `TNagy.Blazor.BrowserAI`). |
| `TNagy.Blazor.BrowserAI.Tests/` | MSTest project; references the library. Not packable. |
| `.github/workflows/publish-nuget.yml` | Builds, tests, packs and pushes to NuGet.org on each push to `main`. Version is `0.0.0.<run number>`. |

## Layers

1. **Models and providers** (`Models/`, `Providers/`): descriptors, the catalog, one `IBrowserRuntimeProvider` per runtime
   that decides whether it can run on this device. Pure logic, no JS.
2. **Runtime services** (`Runtime/`): `BrowserModelService` lists, loads and unloads models; `BrowserMemoryPolicy` checks memory;
   `OpenAiEndpointRegistry` manages endpoints. `BrowserAiRuntime` is the only class that talks to JavaScript.
3. **Chat** (`Chat/`): `BrowserChatSession` runs the tool loop; `ToolCallProtocol` parses text `<tool_call>` blocks so tool use
   does not depend on any runtime's API.
4. **UI** (`Components/`): Razor components over the services.
5. **Browser code** (`wwwroot/`): `ai-browser-models.js` (main thread, Prompt API) and a Web Worker for WebLLM, Transformers.js,
   LiteRT-LM, wllama and WebNN.

Extension points: `IBrowserRuntimeProvider` (new runtime status), `IBrowserTool` (new tools), `IOpenAiEndpoints`.

## Review findings

Fixed in this change:

- **Endpoint models ignored the runtime switch.** `RuntimeEnabled["openai"] = false` hid nothing for endpoint models, so they
  could still load. Endpoint runtime status now goes through the same `Configured` check as the browser runtimes.
- **`BrowserModelService` needs `HttpClient`, which Blazor Server does not register.** `AddBrowserModels` now adds a scoped
  `HttpClient` when none is registered (`TryAdd`, so Blazor WebAssembly's registration is kept).
- **Build and test wiring was incomplete.** The library had no target framework or nullable setting, and the test project had
  no test SDK or MSTest references. Both are fixed; the solution builds and 47 tests pass.

Open, for the owner to decide:

- **Licence is not chosen.** The package has no `PackageLicenseExpression`, so NuGet shows a warning on pack. Pick a licence
  and set it in `Directory.Build.props`.
- **Third-party scripts load from `esm.run` without integrity checks.** The worker imports WebLLM, Transformers.js, LiteRT-LM and
  wllama from a CDN at pinned versions, but without Subresource Integrity, and `@huggingface/transformers@4` is a major-only pin.
  Hosts with a strict CSP must allow `esm.run`. Consider vendoring the modules or pinning exact versions.
- **Live models are not in the test suite.** Tests use fakes. Browser behaviour is verified only by hand.
- **Thread safety of `BrowserModelService.Loaded`.** It reads `_loaded` without taking the gate. It is safe in the usual single-
  threaded Blazor circuit, but not for other callers.
- **Build warnings BL0012 and BL0016.** `BrowserAiRuntime` calls JS interop without try/catch in several places (the caller
  translates failures), and `BrowserModelPicker.RefreshAsync` calls `StateHasChanged` unnecessarily. Harmless, but noisy.

## Publishing

Pack locally:

```bash
dotnet pack TNagy.Blazor.BrowserAI/TNagy.Blazor.BrowserAI.csproj -c Release -p:BuildNumber=1 -o artifacts
```

Release: merging to `main` runs the workflow, which pushes `*.nupkg` and `*.snupkg` to NuGet.org by trusted publishing (OIDC).
No API key is stored. One-time setup:

1. On nuget.org, add a Trusted Publishing policy for the owner `nagytam`, repository `nagytam/TNagy.Blazor.BrowserAI`, workflow
   `publish-nuget.yml`.
2. In the GitHub repo, add the repository variable `NUGET_USER` with your NuGet.org username.
