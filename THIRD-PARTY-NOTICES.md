# Third-party notices

TNagy.Blazor.BrowserAI is released under the MIT License (see [LICENSE](LICENSE)). It uses the third-party components listed
here. Their licence texts are in the [licenses](licenses) folder, and the package ships this file and that folder.

## How the components reach your app

- **Code loaded at run time.** The library does not bundle the JavaScript of the runtimes. The worker
  (`wwwroot/ai-browser-models-worker.js`) imports the modules listed below from `https://esm.run` when a model that needs them
  is loaded. Each module is pinned to the exact version in the table, so the code that runs is the code listed here.
- **NuGet dependency.** `Microsoft.AspNetCore.Components.Web` is installed with the package.
- **Not shipped.** The test packages (MSTest and the test SDK) are used only to build and test the library. They are not in the
  package.

## Runtime JavaScript

| Component | Version | Licence | Source | Licence file |
| --- | --- | --- | --- | --- |
| `@mlc-ai/web-llm` (WebLLM) | 0.2.89 | Apache-2.0 | https://github.com/mlc-ai/web-llm | [licenses/web-llm-LICENSE.txt](licenses/web-llm-LICENSE.txt) |
| `@huggingface/transformers` (Transformers.js) | 4.3.2 | Apache-2.0 | https://github.com/huggingface/transformers.js | [licenses/transformers-LICENSE.txt](licenses/transformers-LICENSE.txt) |
| `@litert-lm/core` (LiteRT-LM) | 0.21.0 | Apache-2.0 | https://github.com/google-ai-edge/LiteRT-LM | The npm package ships no licence file. The licence is the Apache License 2.0; the standard text is in [licenses/transformers-LICENSE.txt](licenses/transformers-LICENSE.txt). |
| `@wllama/wllama` (wllama, llama.cpp for WebAssembly) | 3.6.1 | MIT | https://github.com/ngxson/wllama | [licenses/wllama-LICENCE.txt](licenses/wllama-LICENCE.txt) |

Copyright notices:

- `@wllama/wllama`: Copyright (c) 2024 Xuan Son NGUYEN.
- The other packages state their copyright in their licence files.

## NuGet dependency

| Package | Version | Licence |
| --- | --- | --- |
| `Microsoft.AspNetCore.Components.Web` | 11.0.1 | MIT, © Microsoft Corporation |

## Models

The library does not contain model weights. A visitor who loads a model downloads it from its host, and the model's own licence
applies to that use. The table gives the licence of the upstream model that each catalog entry is built from. The catalog
conversions (MLC, ONNX, GGUF and LiteRT-LM builds) state no licence of their own, or repeat the upstream one, so check the
upstream model before you redistribute or fine-tune one.

The licence of each catalog entry is also declared in code (`License`, `LicenseUrl` and `LicenseRestricted` in
`Providers/BrowserModelCatalog.cs`), and a test checks that every entry declares one. "Restricted" means the licence adds use
conditions beyond permissive terms.

| Catalog entries (families) | Published by | Derived from | Licence |
| --- | --- | --- | --- |
| Gemini Nano (Prompt API) | Google, built into Chrome | Not applicable | Google's terms for Chrome's built-in model. Not distributed here. |
| Llama 3.2 1B and 3B, Hermes 3 Llama 3.2 3B (WebLLM) | mlc-ai, NousResearch | meta-llama/Llama-3.2-1B-Instruct, -3B-Instruct; NousResearch/Hermes-3-Llama-3.2-3B | Llama 3.2 Community License (restricted). Requires the "Built with Llama" notice and the acceptable-use policy. |
| Llama 3.1 8B and 70B, Hermes 3 Llama 3.1 8B (WebLLM) | mlc-ai, NousResearch | meta-llama/Llama-3.1-8B-Instruct, -70B-Instruct | Llama 3.1 Community License (restricted). |
| Llama 3 8B and 70B, Hermes 2 Theta and Hermes 2 Pro Llama 3 8B (WebLLM) | mlc-ai, NousResearch | meta-llama/Meta-Llama-3-8B-Instruct; NousResearch Hermes models | Meta Llama 3 Community License (restricted). |
| Llama 2 7B and 13B chat (WebLLM) | mlc-ai | meta-llama/Llama-2-7b-chat-hf, -13b-chat-hf | Llama 2 Community License (restricted). |
| DeepSeek-R1-Distill-Qwen 7B (WebLLM) | mlc-ai | deepseek-ai/DeepSeek-R1-Distill-Qwen-7B (built on Qwen2.5-Math-7B) | MIT, as the distilled weights are published; the Qwen2.5-Math base is Apache-2.0. |
| DeepSeek-R1-Distill-Llama 8B (WebLLM) | mlc-ai | deepseek-ai/DeepSeek-R1-Distill-Llama-8B (built on Llama 3.1 8B) | Llama 3.1 Community License (restricted). |
| Hermes 2 Pro Mistral 7B, OpenHermes 2.5 and NeuralHermes 2.5 Mistral 7B, Mistral 7B Instruct v0.2 and v0.3 (WebLLM) | mlc-ai, NousResearch, teknium, mistralai | Mistral-7B derivatives | Apache-2.0 |
| Phi-2, Phi-1.5, Phi-3, Phi-3.5 (text and vision), Phi-4-mini (WebLLM) | mlc-ai | microsoft/phi-* | MIT |
| WizardMath 7B V1.1 (WebLLM) | mlc-ai | WizardLMTeam/WizardMath-7B-V1.1 | Microsoft Research License (restricted). The licence text is in the upstream repository. |
| Gemma 2B, Gemma 2 2B, 2B-jpn, 9B, Gemma 3 1B (WebLLM) | mlc-ai | google/gemma-* | Gemma Terms of Use (restricted). |
| Gemma 4 E2B (WebLLM and LiteRT-LM) | mlc-ai, litert-community | google/gemma-4-E2B-it | Apache-2.0 (as stated on Google's Gemma 4 pages) |
| Qwen 2.5 0.5B, 1.5B, 7B; Qwen 2.5 Coder 0.5B, 1.5B, 7B; Qwen 2.5 Math 1.5B (WebLLM, Transformers.js, wllama, ONNX) | mlc-ai, onnx-community, Qwen | Qwen/Qwen2.5-* | Apache-2.0 |
| Qwen 2.5 3B; Qwen 2.5 Coder 3B (WebLLM) | mlc-ai | Qwen/Qwen2.5-3B-Instruct, Qwen/Qwen2.5-Coder-3B-Instruct | Qwen Research License (restricted). Some third-party copies are labelled Apache-2.0; the official repositories state this licence. |
| Qwen 2 0.5B, 1.5B, 7B; Qwen 2 Math 1.5B and 7B (WebLLM) | mlc-ai | Qwen/Qwen2-* | Apache-2.0 |
| Qwen 3 0.6B, 1.7B, 4B, 8B; Qwen 3 0.6B (Transformers.js) (WebLLM, Transformers.js) | mlc-ai, onnx-community | Qwen/Qwen3-* | Apache-2.0 |
| Qwen 3.5 0.8B, 2B, 4B, 9B (WebLLM) | mlc-ai | Qwen/Qwen3.5-* | Apache-2.0 (verified on the 0.8B model card; the other sizes are assumed to match) |
| Qwen 2.5 0.5B (GGUF, wllama) | Qwen | Qwen/Qwen2.5-0.5B-Instruct-GGUF | Apache-2.0 |
| StableLM 2 Zephyr 1.6B (WebLLM) | mlc-ai | stabilityai/stablelm-2-zephyr-1_6b | StabilityAI Non-Commercial Research Community License (restricted). Commercial use needs a separate agreement with Stability AI. |
| SmolLM2 (135M, 360M, 1.7B), SmolLM3 3B (WebLLM) | mlc-ai, HuggingFaceTB | HuggingFaceTB/SmolLM* | Apache-2.0 |
| OLMo 2 (1B and 7B) (WebLLM) | mlc-ai | allenai/OLMo-2-* | Apache-2.0 |
| RedPajama-INCITE-Chat 3B, TinyLlama 1.1B Chat v0.4 and v1.0 (WebLLM) | mlc-ai | togethercomputer/RedPajama-INCITE-Chat-3B-v1, TinyLlama/TinyLlama-1.1B-Chat-* | Apache-2.0 |
| Ministral 3 3B, Reasoning and Instruct (WebLLM) | mlc-ai | mistralai/Ministral-3-3B-* | Apache-2.0 |
| MiniCPM5 2B (WebLLM) | mlc-ai | openbmb/MiniCPM5-2B | Apache-2.0 (as reported; the licence text was not read directly) |
| LFM2.5 350M and 1.2B (WebLLM) | mlc-ai | LiquidAI/LFM2.5-* | LFM Open License v1.0 (restricted). The commercial-use terms are in the licence file of each model. |
| Qwen 3 0.6B and Qwen 2.5 0.5B (Transformers.js, ONNX, WebNN) | onnx-community | Qwen/Qwen3-0.6B, Qwen/Qwen2.5-0.5B-Instruct | Apache-2.0 |

The Llama 3.2 licence text is available from https://www.llama.com/llama3_2/license/ and is not copied into this repository.

## Keeping this file current

When a pinned version changes in `wwwroot/ai-browser-models-worker.js`, or a model is added to
`Providers/BrowserModelCatalog.cs`:

1. Update the row in the table above, and replace the licence file in `licenses/` with the one from the new package version.
2. Check the licence of any new model and add a row to the models table.
