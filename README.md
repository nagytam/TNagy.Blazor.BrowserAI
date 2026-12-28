# TNagy.Blazor.BrowserAI

Razor components and services that list, load and chat with small language models that run **in the browser**, for Blazor
Server and Blazor WebAssembly apps.

Supported runtimes:

| Runtime | Models | Needs |
| --- | --- | --- |
| Chrome built-in model (Prompt API) | Gemini Nano | Chrome 138+ desktop |
| WebLLM (MLC) | Qwen, Llama builds | WebGPU |
| Transformers.js | ONNX models | WebGPU, or CPU fallback |
| LiteRT-LM | `.litertlm` models (Gemma) | WebGPU |
| wllama (llama.cpp) | GGUF models | WebAssembly |
| WebNN (experimental) | ONNX models | `navigator.ml` |
| OpenAI-compatible endpoints | Any model the endpoint lists | CORS on the endpoint |

MCP servers (Streamable HTTP) add tools to the chat, next to the model's own tools. See `IMcpServers`.

## Supported interfaces

The runtimes use these browser interfaces. `GetHardwareAsync` and the device page report which ones the visitor's browser has.

| Interface | Used by | Needed for |
| --- | --- | --- |
| Prompt API | Chrome built-in model | Chrome 138 or newer on desktop; not offered on mobile browsers |
| WebGPU | WebLLM and LiteRT-LM (required); Transformers.js (faster, with a CPU fallback) | Chrome 113 or newer, with a usable GPU adapter |
| WebNN (`navigator.ml`) | WebNN runtime (experimental) | A Chromium-based browser with WebNN enabled; the model needs a WebNN-ready config |
| WebAssembly | wllama (CPU) | Any modern browser; slower than the GPU runtimes |
| `fetch` with CORS | OpenAI-compatible endpoints | The endpoint must allow requests from the app's origin |

Browsers do not expose a TPU to web pages, so the library does not detect one.

## Supported models

The catalog lists these browser models by default: Gemini Nano, every chat model in the WebLLM prebuilt list for
`@mlc-ai/web-llm` 0.2.89 (the version the worker loads), and the Transformers.js, LiteRT-LM, wllama and WebNN models in the table. Embedding models and Base
checkpoints are left out, and commented-out WebLLM entries are not listed. `BrowserModelOptions.Models` can replace or extend the list. Memory is the
size the catalog declares for one model; a model that does not fit the memory budget is listed as blocked, not hidden.

| Model | Runtime | Parameters | Type | Memory (MB) | Score |
| --- | --- | --- | --- | --- | --- |
| Gemini Nano | Chrome built-in (Prompt API) | 3.25 B | Instruct | not declared | 17.35 (estimated) |
| Gemma 4 E2B (LiteRT-LM) | LiteRT-LM | not declared | Instruct | 2600 | 14.90 (estimated) |
| Qwen 2.5 0.5B (GGUF, wllama) | wllama | 0.5 B | Instruct | 700 | 10.11 (benchmarked) |
| WebLLM prebuilt models (167) | WebLLM | 0.1 to 70 B | Instruct or Reasoning | 360 to 31,153 | 2.82 to 43.41 (benchmarked, 106 models); 5.30 to 32.89 (estimated, 61 models) |
| Qwen 2.5 0.5B (ONNX, WebNN) | WebNN | 0.5 B | Instruct | 900 | 10.11 (benchmarked) |
| Qwen 3 0.6B | Transformers.js | 0.6 B | Reasoning | 900 | 8.80 (estimated) |
| Llama 3.2 1B (WebLLM, q4f16) | WebLLM | 1.2 B | Instruct | 879 | 14.44 (benchmarked) |

A **benchmarked** score is a published benchmark result for the model, and `ScoreSource` names it. An **estimated** score is
fitted from the benchmarked scores, so both sit on one scale: the fit is `score = 11.39 + 5.06 × ln(parameters in billions)`
(R² 0.39, from the 108 benchmarked models). An estimate reflects size only, not model family or quality. The model list is also
extended by each OpenAI-compatible endpoint the visitor adds; endpoint models are not scored or ranked.

**Benchmarked scores** are the Open LLM Leaderboard v2 average (the mean of six normalized benchmarks) from the leaderboard dataset
(`open-llm-leaderboard/contents`). They belong to the base checkpoint of each model, not to the quantized or converted build
the catalog loads, so a build's own result can differ. The leaderboard's six normalized results are listed in `Benchmarks`.

### Published benchmarks

These are the results the model publishers report, copied into the catalog as `BrowserModelDescriptor.Benchmarks`. They are
information only: they do not change the score or the ranking. Each result keeps its metric and, where the source gives one, its
evaluation setting. The sources are the model cards on Hugging Face.

| Model | Benchmark | Score | Metric | Setting |
| --- | --- | --- | --- | --- |
| Llama 3.2 1B | MMLU | 49.3 | macro-average accuracy | 5-shot |
| Llama 3.2 1B | IFEval | 59.5 | average of prompt and instruction accuracy | 0-shot |
| Llama 3.2 1B | GSM8K | 44.4 | exact match | 8-shot, CoT |
| Llama 3.2 1B | MATH | 30.6 | final exact match | 0-shot, CoT |
| Llama 3.2 1B | ARC-Challenge | 59.4 | accuracy | 0-shot |
| Llama 3.2 1B | GPQA | 27.2 | accuracy | 0-shot |
| Llama 3.2 1B | HellaSwag | 41.2 | accuracy | 0-shot |
| Llama 3.2 1B | BFCL V2 | 25.7 | accuracy | 0-shot |
| Llama 3.2 1B | MGSM | 24.5 | exact match | 0-shot, CoT |
| Gemma 4 E2B | MMLU Pro | 60.0 | accuracy | |
| Gemma 4 E2B | GPQA Diamond | 43.4 | accuracy | |
| Gemma 4 E2B | AIME 2026 (no tools) | 37.5 | accuracy | |
| Gemma 4 E2B | LiveCodeBench v6 | 44.0 | pass rate | |
| Gemma 4 E2B | Codeforces | 633 | ELO | |
| Gemma 4 E2B | Tau2 (average of 3 runs) | 24.5 | accuracy | |
| Gemma 4 E2B | BigBench Extra Hard | 21.9 | accuracy | |
| Gemma 4 E2B | MMMLU | 67.4 | accuracy | |
| Gemma 4 E2B | MMMU Pro | 44.2 | accuracy | |
| Gemma 4 E2B | MATH-Vision | 52.4 | accuracy | |
| Gemma 4 E2B | MedXPertQA MM | 23.5 | accuracy | |
| Gemma 4 E2B | OmniDocBench 1.5 | 0.290 | average edit distance (lower is better) | |
| Gemma 4 E2B | CoVoST | 33.47 | score | |
| Gemma 4 E2B | FLEURS | 0.09 | error rate (lower is better) | |
| Gemma 4 E2B | MRCR v2, 8-needle, 128K | 19.1 | average | |

The Gemma results are for the instruction-tuned `google/gemma-4-E2B-it`; the LiteRT-LM build in the catalog is a conversion of
that model. The Llama results are from Meta's model card, read on a gated page.

The Gemma 3 1B and LFM2.5 1.2B Instruct results (in the catalog's `Benchmarks`) come from the publishers' own pages (Google's model card and Liquid AI's
LFM2.5 announcement) and are vendor-reported. The Gemma 3 1B results are 0-shot, and the Gemma results are shown without a 5-shot
MMLU figure because the card gives none for the 1B model.

The Open LLM Leaderboard sub-results are in the `Benchmarks` of each benchmarked model in the catalog, not in the table above.

No benchmark results are listed for these models, because no comparable published result was found:

- **Gemini Nano:** Google and Chrome publish no benchmark scores for the built-in model.
- **Qwen 3 0.6B, Qwen 3 and Qwen 3.5 builds:** the Qwen 3 results differ between third-party sites, and the Qwen 3 blog's
  charts are images. The Open LLM Leaderboard has no entry for them.
- **SmolLM3 3B:** only partial, conflicting results were found across mirrors of its card.

## Install

```bash
dotnet add package TNagy.Blazor.BrowserAI
```

## Register

```csharp
builder.Services.AddBrowserModels(options =>
{
    options.MemoryBudgetFraction = 0.5;
});
```

Add the component to a page:

```razor
<BrowserAiPanel SystemPrompt="You are a helpful assistant." />
```

The library's JavaScript is served from `_content/TNagy.Blazor.BrowserAI/`; the page must allow it to load the runtimes from
`esm.run` (WebLLM, Transformers.js, LiteRT-LM and wllama) when those runtimes are used.

## Choosing a model

Each catalog model has a `Type` (`Instruct` or `Reasoning`) and a `Score`. The score is benchmarked (`ScoreIsBenchmarked` is
true, with a `ScoreSource`) or estimated (`ScoreIsBenchmarked` is false). Estimated scores follow the size fit above. Replace a
score in `BrowserModelOptions.Models` if you have your own.

`GetRecommendationAsync` (on `IBrowserModelService`) picks the best model this device can run. It starts from the score and
adjusts it for the hardware: +10 when the runtime uses the GPU (WebGPU), the NPU (WebNN) or Chrome's built-in accelerator;
-5 when it runs on the CPU; -10 for experimental WebNN; -3 when the model needs more than three quarters of the memory budget; -5 for a model over
1 B parameters on two CPU cores or fewer. Endpoint models are not ranked. `GetHardwareAsync` returns the profile it reads:
CPU cores, memory, WebGPU, the WebNN devices (`npu`, `gpu`, `cpu`) and the browser. Browsers do not expose a TPU to web pages, so
a TPU is not detected.

`BrowserBestModel` shows the recommended model by name, with a button to load it. `BrowserDeviceCapabilities` shows what this
device can do: the browser, memory, CPU, GPU, NPU and TPU, the browser interfaces (Prompt API, WebGPU, WebNN) and the models that
can run here. Both are sections of `BrowserAiPanel`, and they can also be used on their own. Colours come from `--bm-*` CSS
custom properties, which a host can override, and the panel follows the visitor's dark-mode setting.

## Examples

`TNagy.Blazor.BrowserAI.App` is a Blazor Web App that shows every control, one page each, with the options it accepts. Run it
from the repository root:

```bash
dotnet run --project TNagy.Blazor.BrowserAI.App
```

Then open the address it prints (`http://localhost:5040` by default). The pages are:

| Page | Shows |
| --- | --- |
| `/panel` | `BrowserAiPanel`, with the system prompt, tools and `ModelLoaded` |
| `/best-model` | `BrowserBestModel` |
| `/model-picker` | `BrowserModelPicker` |
| `/device-capabilities` | `BrowserDeviceCapabilities` |
| `/feature-tile` | `BrowserFeatureTile`, in each state |
| `/endpoints` | `OpenAiEndpoints`, and `McpServers` |
| `/capabilities` | `BrowserModelCapabilitiesView` |
| `/chat` | `BrowserChat`, with a custom tool |
| `/section` | `BrowserAiSection` and its error boundary |
| `/headless` | No library control: the service and a chat session |

### Headless use

The controls are optional. Any component or service can inject `IBrowserModelService`, load a model and chat with it. This sketch uses the same calls as the
`/headless` page, which loads the model from a button instead:

```razor
@inject IBrowserModelService Models

@code {
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;

        var recommendation = await Models.GetRecommendationAsync();
        var instance = Models.Current ?? await Models.LoadAsync(recommendation!.Listing.Model.Id);
        var session = new BrowserChatSession(instance, Array.Empty<IBrowserTool>(), "You are a concise assistant.");
        var reply = await session.SendAsync("Summarise the Blazor render modes in one sentence.");
        Console.WriteLine(reply.Text);
    }
}
```

Chrome's built-in model downloads only from a user gesture, so for Gemini Nano call `LoadAsync` from a button press. Prerendering
runs before the browser exists, so start the work in `OnAfterRenderAsync(firstRender: true)`, as above.

## Several models at once

`LoadAsync` replaces every loaded model. To keep the others, use `LoadAlongsideAsync`: each model gets its own slot and
runs on its own, from any runtime (WebLLM, Transformers.js, Gemini Nano, wllama, and endpoint models). Use `Loaded` for the
list, `UnloadAsync(instance)` for one model, and `LoadedChanged` to refresh a view.

```csharp
var fast = await Models.LoadAsync("Llama-3.2-1B-Instruct-q4f32_1-MLC");
var other = await Models.LoadAlongsideAsync("gemini-nano");

// Both answer at once; each instance keeps its own slot.
var answers = await Task.WhenAll(Models.Loaded.Select(m => m.GenerateAsync(prompt, new GenerationOptions())));
```

Memory is summed over the loaded models. `GetMemoryUsageAsync()` returns the total of their declared `MemoryMb`, the budget
(`MemoryBudgetFraction` of the device memory) and what is left. The total excludes:

- endpoint models, which run on a remote server;
- browser models that declare no memory, such as Gemini Nano; these are counted in `UnmeasuredModels`, so the total is a
  lower bound when one is loaded.

A model that is already loaded is refused. When the device memory is not reported, there is no budget, and the models are
loaded without a memory check.

## Notes

- Services are scoped: in Blazor Server each circuit has its own loaded model.
- Tool use is text-based (`<tool_call>` blocks), so it works with every runtime. `CurrentTimeTool` is included by default.
- An API key entered for an endpoint is kept in memory for the session only.

## License

MIT. See [LICENSE](LICENSE). The third-party runtimes and models that the library uses, with their licences, are listed in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
