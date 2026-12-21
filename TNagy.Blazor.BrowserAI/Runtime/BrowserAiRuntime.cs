using Microsoft.JSInterop;
using TNagy.Blazor.BrowserAI.Models;

namespace TNagy.Blazor.BrowserAI.Runtime;

/// <summary>
/// Calls the library's ai-browser-models.js module. The module is imported on first use, so a page that never shows the
/// library never loads it. Every failure in the browser is reported as a <see cref="BrowserRuntimeException"/> with the reason.
/// Cancelling a call stops the wait, not the work in the browser; a cancelled boot is undone by the caller with UnloadAsync.
/// </summary>
public sealed class BrowserAiRuntime(IJSRuntime js) : IBrowserAiRuntime
{
    private const string ModulePath = "./_content/TNagy.Blazor.BrowserAI/ai-browser-models.js";
    private Task<IJSObjectReference>? _module;

    public async Task<BrowserProbeResult> ProbeAsync(CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        return await Run("check the browser", () => module.InvokeAsync<BrowserProbeResult>("probe", ct, Array.Empty<object?>()));
    }

    public async Task<BrowserRuntimeFacts> BootAsync(string runtimeId, string modelId, string slot, IProgress<BrowserModelLoadProgress>? progress, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        using var sink = DotNetObjectReference.Create(new ProgressSink(progress));
        return await Run($"load {modelId}", () => module.InvokeAsync<BrowserRuntimeFacts>("boot", ct, new object?[] { runtimeId, modelId, sink, slot }));
    }

    public async Task<string> GenerateAsync(string slot, IReadOnlyList<PromptMessage> messages, GenerationOptions options, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        return await Run("run the model", () => module.InvokeAsync<string>("generate", ct, new object?[] { slot, messages, options }));
    }

    public async Task InterruptAsync(string slot, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        await RunVoid("interrupt the model", () => module.InvokeVoidAsync("interrupt", ct, new object?[] { slot }));
    }

    public async Task UnloadAsync(string slot, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        await RunVoid("unload the model", () => module.InvokeVoidAsync("unload", ct, new object?[] { slot }));
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is null)
        {
            return;
        }

        try
        {
            var module = await _module;
            await module.DisposeAsync();
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or BrowserModelException)
        {
            // The circuit or the page is already gone, so the module has nothing left to release.
        }
    }

    private async Task<IJSObjectReference> ModuleAsync(CancellationToken ct)
    {
        var pending = _module ??= js.InvokeAsync<IJSObjectReference>("import", ModulePath).AsTask();
        try
        {
            return await pending.WaitAsync(ct);
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            throw Translate("load the browser module", exception);
        }
        finally
        {
            // A failed import is not cached, so the next call tries again.
            if (pending.IsFaulted)
            {
                _module = null;
            }
        }
    }

    private static async Task<T> Run<T>(string action, Func<ValueTask<T>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            throw Translate(action, exception);
        }
    }

    private static async Task RunVoid(string action, Func<ValueTask> call)
    {
        try
        {
            await call();
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            throw Translate(action, exception);
        }
    }

    // A closed page is reported as such, because the visitor cannot fix it by retrying the same action.
    private static BrowserRuntimeException Translate(string action, Exception exception) => exception switch
    {
        JSDisconnectedException => new BrowserRuntimeException($"The page closed before the browser could {action}.", exception),
        _ => new BrowserRuntimeException($"The browser could not {action}: {exception.Message}", exception),
    };

    /// <summary>Receives the load progress that the JavaScript side reports during a boot.</summary>
    private sealed class ProgressSink(IProgress<BrowserModelLoadProgress>? progress)
    {
        [JSInvokable]
        public void OnProgress(double fraction, string message) => progress?.Report(new BrowserModelLoadProgress(fraction, message));
    }
}
