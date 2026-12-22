using Microsoft.JSInterop;
using TNagy.Blazor.BrowserAI.Models;

namespace TNagy.Blazor.BrowserAI.Runtime;

/// <summary>A model that is loaded and ready to answer.</summary>
public interface IBrowserModelInstance
{
    BrowserModelDescriptor Model { get; }

    BrowserModelCapabilities Capabilities { get; }

    /// <summary>Runs one generation. Cancelling the token interrupts the answer in the browser.</summary>
    Task<string> GenerateAsync(IReadOnlyList<PromptMessage> messages, GenerationOptions options, CancellationToken ct = default);
}

/// <summary>Runs generations one at a time in its slot of the runtime.</summary>
internal sealed class BrowserModelInstance(BrowserModelDescriptor model, BrowserModelCapabilities capabilities, IBrowserAiRuntime runtime, string slot) : IBrowserModelInstance
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public BrowserModelDescriptor Model { get; } = model;

    public BrowserModelCapabilities Capabilities { get; } = capabilities;

    public async Task<string> GenerateAsync(IReadOnlyList<PromptMessage> messages, GenerationOptions options, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            // The registration is disposed inside the gate. Disposed after the release, a cancel that arrives in that gap
            // would interrupt the next caller's generation.
            using var registration = ct.Register(Interrupt);
            return await runtime.GenerateAsync(slot, messages, options, ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    private void Interrupt() => _ = InterruptQuietlyAsync();

    private async Task InterruptQuietlyAsync()
    {
        try
        {
            await runtime.InterruptAsync(slot);
        }
        catch (Exception exception) when (exception is BrowserModelException or JSDisconnectedException)
        {
            // The answer is being cancelled anyway; a runtime that is already gone has nothing to interrupt.
        }
    }
}
