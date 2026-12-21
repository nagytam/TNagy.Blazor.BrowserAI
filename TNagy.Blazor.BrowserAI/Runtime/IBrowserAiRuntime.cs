using TNagy.Blazor.BrowserAI.Models;

namespace TNagy.Blazor.BrowserAI.Runtime;

/// <summary>What the browser reports about its runtimes on this device.</summary>
/// <param name="WebNn">Whether the browser exposes navigator.ml (the WebNN API).</param>
/// <param name="Browser">Which browser this is, read from its user agent. Null when the page could not report it.</param>
/// <param name="Memory">The memory the browser reports. Null when the page could not report it.</param>
/// <param name="WebNnDevices">
/// The WebNN device types that could be opened here: "npu", "gpu" and "cpu". Empty when WebNN is absent, and null when the
/// page did not check them.
/// </param>
public sealed record BrowserProbeResult(
    PromptApiProbe PromptApi,
    WebGpuProbe WebGpu,
    bool WebNn = false,
    BrowserIdentity? Browser = null,
    MemoryProbe? Memory = null,
    IReadOnlyList<string>? WebNnDevices = null);

/// <summary>The browser's name, version and engine (Chromium, Gecko, WebKit or unknown), with its platform. "Unknown" when the user agent is unrecognised.</summary>
public sealed record BrowserIdentity(string Name, string? Version, string Engine, string Platform, bool Mobile);

/// <summary>
/// The memory the browser reports. <see cref="DeviceMemoryGb"/> comes from navigator.deviceMemory, which only Chromium
/// reports: it is the total device memory, rounded and capped at 8 GB, not the memory that is free now.
/// </summary>
public sealed record MemoryProbe(double? DeviceMemoryGb, int? CpuCores);

/// <summary>The Prompt API's state. <see cref="Availability"/> is the browser's word: available, downloadable, downloading or unavailable.</summary>
public sealed record PromptApiProbe(bool Supported, string Availability, string? Error);

/// <summary>The WebGPU state: whether the API exists, whether an adapter is usable and whether 16-bit shaders are offered.</summary>
public sealed record WebGpuProbe(bool Supported, bool Adapter, bool ShaderF16);

/// <summary>
/// Facts a runtime reports once a model is loaded. A null field means the runtime did not report it, so the catalog's
/// declaration is used instead.
/// </summary>
public sealed record BrowserRuntimeFacts(bool? Vision, bool? Audio, int? ContextWindowTokens, string? Device);

/// <summary>The calls the library makes into the browser. <see cref="BrowserAiRuntime"/> is the JavaScript implementation.</summary>
public interface IBrowserAiRuntime : IAsyncDisposable
{
    Task<BrowserProbeResult> ProbeAsync(CancellationToken ct = default);

    /// <summary>Loads a model into a slot, replacing the model that was there. Returns the facts the runtime reports.</summary>
    Task<BrowserRuntimeFacts> BootAsync(string runtimeId, string modelId, string slot, IProgress<BrowserModelLoadProgress>? progress, CancellationToken ct = default);

    Task<string> GenerateAsync(string slot, IReadOnlyList<PromptMessage> messages, GenerationOptions options, CancellationToken ct = default);

    /// <summary>Stops the answer that is running in a slot, if any.</summary>
    Task InterruptAsync(string slot, CancellationToken ct = default);

    /// <summary>Unloads the model in a slot and frees its memory. Does nothing when the slot is empty.</summary>
    Task UnloadAsync(string slot, CancellationToken ct = default);
}
