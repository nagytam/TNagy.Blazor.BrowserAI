// The browser runtimes of TNagy.Blazor.BrowserAI: Chrome's built-in model through the Prompt API, and the WebLLM (MLC)
// and Transformers.js engines. The Prompt API runs on the page, because Chrome offers it only there. WebLLM and Transformers.js
// run in a worker (ai-browser-models-worker.js), so their inference never blocks the page. A slot holds one loaded model;
// loading into a slot unloads the model that was there before.
const workerUrl = new URL("./ai-browser-models-worker.js", import.meta.url);
const slots = new Map();
const generations = new Map();

// What the browser reports about its runtimes. The C# side turns it into one status per runtime.
export async function probe() {
    const promptApi = { supported: typeof LanguageModel !== "undefined", availability: "unavailable", error: null };
    if (promptApi.supported) {
        try {
            promptApi.availability = await LanguageModel.availability();
        } catch (error) {
            promptApi.error = String(error?.message ?? error);
        }
    }

    const adapter = await webGpuAdapter();
    return {
        promptApi,
        webGpu: {
            supported: !!navigator.gpu,
            adapter: adapter !== null,
            shaderF16: adapter?.features.has("shader-f16") ?? false,
        },
        webNn: typeof navigator.ml !== "undefined",
        webNnDevices: await webNnDevicesOnce(),
        browser: browserIdentity(),
        memory: memoryProbe(),
    };
}

// The WebNN devices do not change while the page is open, and every probe runs this search. The search is therefore made
// once per page, and later probes reuse its answer.
let webNnDevicesFound = null;
function webNnDevicesOnce() {
    webNnDevicesFound ??= webNnDevices();
    return webNnDevicesFound;
}

// The WebNN device types the browser can open: "npu", "gpu" and "cpu". WebNN does not list its devices, so each type is
// tried by opening a context on it; a type the device lacks makes the call throw. The contexts are dropped at once.
async function webNnDevices() {
    if (typeof navigator.ml === "undefined") {
        return [];
    }

    const found = [];
    for (const deviceType of ["npu", "gpu", "cpu"]) {
        try {
            await navigator.ml.createContext({ deviceType });
            found.push(deviceType);
        } catch {
            // This device type is not present, or the browser refuses it.
        }
    }

    return found;
}

// Which browser this is, read from its user agent. The user-agent rules come first in the list, because Edge and Opera
// also say "Chrome". navigator.userAgentData, where the browser has it, gives the platform and whether it is a mobile one.
function browserIdentity() {
    const ua = navigator.userAgent ?? "";
    const rules = [
        ["Edge", /Edg(?:e|A|iOS)?\/([\d.]+)/, "Chromium"],
        ["Opera", /OPR\/([\d.]+)/, "Chromium"],
        ["Chrome", /Chrome\/([\d.]+)/, "Chromium"],
        ["Firefox", /Firefox\/([\d.]+)/, "Gecko"],
        ["Safari", /Version\/([\d.]+).*Safari\//, "WebKit"],
    ];
    const match = rules
        .map(([name, pattern, engine]) => ({ name, engine, version: ua.match(pattern)?.[1] ?? null }))
        .find((rule) => rule.version !== null);
    const data = navigator.userAgentData;
    return {
        name: match?.name ?? "Unknown",
        version: match?.version ?? null,
        engine: match?.engine ?? "unknown",
        platform: data?.platform ?? navigator.platform ?? "unknown",
        mobile: data?.mobile ?? /Mobi|Android/i.test(ua),
    };
}

// The memory the browser reports. navigator.deviceMemory is Chromium-only, total and capped at 8 GB; it is null elsewhere.
function memoryProbe() {
    return {
        deviceMemoryGb: navigator.deviceMemory ?? null,
        cpuCores: navigator.hardwareConcurrency ?? null,
    };
}

// Loads a model into a slot. Returns the facts the runtime reports: vision, audio, contextWindowTokens and device. A null
// fact means the runtime does not report it.
// A boot can outlive the wait for it: the C# side cancels the wait and then unloads the slot. Each boot and unload of a slot
// takes a generation number, so a boot that finishes after a newer unload is dropped, and its model is released here.
export async function boot(runtimeId, modelId, progressSink, slot = "default") {
    const generation = nextGeneration(slot);
    await unloadSlot(slot);
    const model = await loadRuntime(runtimeId, modelId, (fraction, message) => progressSink.invokeMethodAsync("OnProgress", fraction, message));
    if (generations.get(slot) !== generation) {
        await model.unload();
        throw new Error("The model load was cancelled.");
    }

    slots.set(slot, model);
    return model.facts;
}

export async function generate(slot, messages, options = {}) {
    const model = slots.get(slot);
    if (!model) {
        throw new Error("No model is loaded.");
    }

    return model.generate(messages, options);
}

// Stops the answer that runs in a slot. It returns at once; the running generate call ends soon after.
export function interrupt(slot = "default") {
    slots.get(slot)?.interrupt();
}

export async function unload(slot = "default") {
    nextGeneration(slot);
    return unloadSlot(slot);
}

function nextGeneration(slot) {
    const generation = (generations.get(slot) ?? 0) + 1;
    generations.set(slot, generation);
    return generation;
}

async function unloadSlot(slot) {
    const model = slots.get(slot);
    if (!model) {
        return false;
    }

    slots.delete(slot);
    await model.unload();
    return true;
}

async function loadRuntime(runtimeId, modelId, progress) {
    if (runtimeId === "prompt-api") {
        return loadPromptApi(progress);
    }

    if (runtimeId === "webllm" || runtimeId === "transformers" || runtimeId === "litert-lm" || runtimeId === "wllama" || runtimeId === "webnn") {
        return loadWorkerModel(runtimeId, modelId, progress);
    }

    throw new Error(`Unknown browser runtime: ${runtimeId}`);
}

// Gemini Nano. Each reply runs in a fresh session that starts from the system prompt; the earlier turns are written into the
// prompt as text, so the session keeps no state between replies. The Prompt API takes one system prompt per session.
async function loadPromptApi(progress) {
    if (typeof LanguageModel === "undefined") {
        throw new Error("This browser has no Prompt API, so Gemini Nano cannot run here. Use Chrome 138 or newer, and check chrome://on-device-internals.");
    }

    progress(0, "Checking whether Gemini Nano is on this device");
    const availability = await LanguageModel.availability();
    if (availability === "unavailable") {
        throw new Error("Gemini Nano is unavailable on this device. Chrome needs about 22 GB of free disk space and either a GPU with more than 4 GB of video memory or 16 GB of RAM and 4 CPU cores. chrome://on-device-internals shows the reason.");
    }

    // Chrome starts a download only from a user gesture, so a page that loads on its own has none: the visitor presses Load.
    if (availability !== "available" && !navigator.userActivation?.isActive) {
        throw new Error("Gemini Nano is not ready yet. Press Load to start the download.");
    }

    // Creating a session once makes Chrome download the model when it is missing, and reports the download's progress.
    const warmUp = await LanguageModel.create({
        monitor: (monitor) => monitor.addEventListener("downloadprogress", (event) => progress(event.loaded, "Downloading Gemini Nano")),
    });
    warmUp.destroy();

    const [vision, audio] = await Promise.all([inputSupport("image"), inputSupport("audio")]);
    let controller = null;

    return {
        facts: { vision, audio, contextWindowTokens: null, device: "built-in" },
        async generate(messages) {
            const { system, prompt } = promptFrom(messages);
            controller = new AbortController();
            const session = await LanguageModel.create({
                initialPrompts: system ? [{ role: "system", content: system }] : [],
            });
            try {
                return await session.prompt(prompt, { signal: controller.signal });
            } finally {
                session.destroy();
                controller = null;
            }
        },
        interrupt() {
            controller?.abort();
        },
        async unload() {
            controller?.abort();
        },
    };
}

function promptFrom(messages) {
    const system = messages.filter((message) => message.role === "system").map((message) => message.content).join("\n\n");
    const turns = messages.filter((message) => message.role !== "system");
    const latest = turns[turns.length - 1]?.content ?? "";
    const earlier = turns.slice(0, -1).map((message) => `${message.role === "user" ? "User" : "Assistant"}: ${message.content}`);
    const prompt = earlier.length === 0
        ? latest
        : `Earlier in this conversation:\n${earlier.join("\n")}\n\nThe latest message:\n${latest}`;
    return { system, prompt };
}

// Whether the model takes an input type. Any state other than "unavailable" means it can take the type, even before the
// model is downloaded. Null means the browser cannot answer the question.
async function inputSupport(type) {
    try {
        return (await LanguageModel.availability({ expectedInputs: [{ type }] })) !== "unavailable";
    } catch {
        return null;
    }
}

// WebLLM and Transformers.js. The worker is terminated when the model is unloaded, which frees its memory with it. A request
// still waiting when the worker ends is rejected.
async function loadWorkerModel(runtimeId, modelId, progress) {
    const worker = new Worker(workerUrl, { type: "module" });
    const pending = new Map();
    let nextId = 1;
    let ended = false;

    const endWith = (reason) => {
        ended = true;
        for (const { reject } of pending.values()) {
            reject(new Error(reason));
        }

        pending.clear();
        worker.terminate();
    };

    worker.onmessage = (event) => {
        const message = event.data;
        if (message.type === "progress") {
            progress(message.progress, message.text);
            return;
        }

        const request = pending.get(message.id);
        if (!request) {
            return;
        }

        pending.delete(message.id);
        if (message.ok) {
            request.resolve(message.result);
        } else {
            request.reject(new Error(message.error));
        }
    };

    worker.onerror = (event) => endWith(event.message || "The model worker failed.");
    // A message the page cannot read would otherwise leave its request waiting forever.
    worker.onmessageerror = () => endWith("The model worker sent a message that could not be read.");

    const send = (message) => {
        if (ended) {
            return Promise.reject(new Error("The model was stopped."));
        }

        return new Promise((resolve, reject) => {
            const id = nextId++;
            pending.set(id, { resolve, reject });
            worker.postMessage({ ...message, id });
        });
    };

    try {
        const facts = await send({ type: "boot", runtime: runtimeId, modelId });
        return {
            facts,
            generate: (messages, options) => send({ type: "ask", messages, options }),
            interrupt() {
                if (!ended) {
                    worker.postMessage({ type: "interrupt" });
                }
            },
            async unload() {
                try {
                    if (!ended) {
                        await send({ type: "stop" });
                    }
                } finally {
                    endWith("The model was stopped.");
                }
            },
        };
    } catch (error) {
        endWith(String(error?.message ?? error));
        throw error;
    }
}

// The GPU adapter WebGPU hands out, or null. Chrome can expose navigator.gpu without an adapter, for example when the GPU
// driver is blocklisted.
async function webGpuAdapter() {
    if (!navigator.gpu) {
        return null;
    }

    try {
        return await navigator.gpu.requestAdapter();
    } catch {
        return null;
    }
}
