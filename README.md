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

The catalog lists these browser models by default. `BrowserModelOptions.Models` can replace or extend the list. Memory is the
size the catalog declares for one model; a model that does not fit the memory budget is listed as blocked, not hidden.

| Model | Runtime | Parameters | Type | Memory (MB) | Score |
| --- | --- | --- | --- | --- | --- |
| Gemini Nano | Chrome built-in (Prompt API) | 3.25 B | Instruct | not declared | 70 |
| Gemma 4 E2B (LiteRT-LM) | LiteRT-LM | not declared | Instruct | 2600 | 75 |
| Qwen 2.5 0.5B (GGUF, wllama) | wllama | 0.5 B | Instruct | 700 | 45 |
| Qwen 2.5 0.5B | WebLLM | 0.5 B | Instruct | 945 | 45 |
| Qwen 2.5 0.5B (ONNX, WebNN) | WebNN | 0.5 B | Instruct | 900 | 45 |
| Qwen 3 0.6B | Transformers.js | 0.6 B | Reasoning | 900 | 55 |
| Llama 3.2 1B | WebLLM | 1.2 B | Instruct | 1130 | 50 |

Scores are editorial estimates for ranking, not benchmarks. The model list is also extended by each OpenAI-compatible endpoint the
visitor adds; endpoint models are not scored or ranked.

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

No benchmark results are published for these models in the catalog, so none are listed:

- **Gemini Nano:** Google and Chrome publish no benchmark scores for the built-in model.
- **Qwen 2.5 0.5B** (WebLLM, GGUF and ONNX builds) and **Qwen 3 0.6B:** the model cards refer to the Qwen blog and technical
  report for their results. The blog pages checked did not give a 0.5B or 0.6B score in text, and the Qwen 3 blog's benchmark
  charts are images.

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

Each catalog model has a `Type` (`Instruct` or `Reasoning`) and a `Score` (0 to 100). The scores are editorial estimates that
rank the models by size and family; they are not measured benchmarks, so replace them in `BrowserModelOptions.Models` if you
have your own.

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
| `/endpoints` | `OpenAiEndpoints` |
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

## Notes

- Services are scoped: in Blazor Server each circuit has its own loaded model.
- Tool use is text-based (`<tool_call>` blocks), so it works with every runtime. `CurrentTimeTool` is included by default.
- An API key entered for an endpoint is kept in memory for the session only.

## License

MIT. See [LICENSE](LICENSE). The third-party runtimes and models that the library uses, with their licences, are listed in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
