# TNagy.Blazor.BrowserAI: architecture

## Solution layout

| Path | Role |
| --- | --- |
| `TNagy.Blazor.BrowserAI.slnx` | The solution: library and tests. |
| `Directory.Build.props` | Shared settings: target framework (net11.0), nullable, implicit usings, version, authors. |
| `Directory.Packages.props` | Central package versions. Projects reference packages without versions. |
| `TNagy.Blazor.BrowserAI/` | Razor class library (NuGet package `TNagy.Blazor.BrowserAI`). |
| `TNagy.Blazor.BrowserAI.Tests/` | MSTest project; references the library. Not packable. |
| `LICENSE` | The library's MIT licence. Packed with the package. |
| `THIRD-PARTY-NOTICES.md` | The third-party runtimes and models, with versions and licences. Packed with the package. |
| `licenses/` | Licence texts of the third-party runtimes. Packed with the package. |
| `.github/workflows/publish-nuget.yml` | Builds, tests, packs and pushes to NuGet.org on each push to `main`. Version is `0.0.0.<run number>`. |

## Layers

1. **Models and providers** (`Models/`, `Providers/`): descriptors, the catalog, one `IBrowserRuntimeProvider` per runtime
   that decides whether it can run on this device. Pure logic, no JS.
2. **Runtime services** (`Runtime/`): `BrowserModelService` lists, loads and unloads models; `BrowserMemoryPolicy` checks memory;
   `OpenAiEndpointRegistry` manages endpoints; `McpServerRegistry` connects to MCP servers over Streamable HTTP and offers their
   tools as `IBrowserTool`s (`Mcp/`). `BrowserAiRuntime` is the only class that talks to JavaScript.
3. **Chat** (`Chat/`): `BrowserChatSession` runs the tool loop; `ToolCallProtocol` parses text `<tool_call>` blocks so tool use
   does not depend on any runtime's API.
4. **UI** (`Components/`): Razor components over the services. `BrowserAiPanel` wraps each section in `BrowserAiSection`, an
   error boundary with a "Try again" button, so one failing section leaves the others working.
5. **Browser code** (`wwwroot/`): `ai-browser-models.js` (main thread, Prompt API) and a Web Worker for WebLLM, Transformers.js,
   LiteRT-LM, wllama and WebNN.

Extension points: `IBrowserRuntimeProvider` (new runtime status), `IBrowserTool` (new tools), `IOpenAiEndpoints`, `IMcpServers`.

## Threading

The services are scoped, so one instance serves one circuit (Blazor Server) or the app (Blazor WebAssembly). Each one is safe
to call from more than one continuation at a time:

- **`BrowserModelService`.** `_gate` serialises loads and unloads and may be held across awaits. `_stateLock` guards the
  loaded-model list and the current model, and is held only for an await-free section. `Current` and `Loaded` read under that
  lock and return snapshots. Events are raised after the lock is released. A model the browser fails to unload stays tracked, so a retry can release it.
- **`OpenAiEndpointRegistry`.** The endpoint list is guarded by a lock and is never held across an await. A refresh works on a
  snapshot, so adding or removing an endpoint during a listing is safe. Each endpoint's result is read and written under its own
  lock.
- **`McpServerRegistry`.** Like the endpoint registry: a lock guards the list and is never held across an await. Tool names are
  assigned under the lock, so two servers cannot get the same name. A chat takes the MCP tools when it attaches; a change while the
  conversation has messages is shown as pending until the chat is cleared.
- **`BrowserChatSession`.** `SendAsync` calls run one at a time (`_sendGate`), so messages from two sends cannot interleave.
  `Messages` returns a snapshot.
- **`BrowserModelInstance` and `OpenAiModelInstance`.** Each serialises its own generations with a gate.
- **`BrowserAiRuntime`.** The JS module is imported once, under a lock.

## Known layering debt

- `Models/` refers to types in `Runtime/` (`BrowserRuntimeFacts`, `BrowserProbeResult`, `BrowserModelCapabilities.Resolve`,
  `BrowserHardwareProfile.From`). The namespaces are public API of the NuGet package, so moving them is a breaking change; the
  plan is to move the probe and facts records into `Models/` in a major version.

## Open items

- **Live models are not in the test suite.** Tests use fakes. Browser behaviour is verified only by hand.
- **Third-party scripts load from `esm.run` without integrity checks.** The worker imports WebLLM, Transformers.js, LiteRT-LM and
  wllama at exact versions (listed in `THIRD-PARTY-NOTICES.md`), but without Subresource Integrity. Hosts with a strict CSP must
  allow `esm.run`, and `cdn.jsdelivr.net` for the wllama WebAssembly file. The Transformers.js and LiteRT-LM pins were set in this round, and have not yet been run in a browser.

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
