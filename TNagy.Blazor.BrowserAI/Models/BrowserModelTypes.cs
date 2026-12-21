namespace TNagy.Blazor.BrowserAI.Models;

/// <summary>What a model is tuned for.</summary>
public enum BrowserModelType
{
    /// <summary>An instruction-tuned chat model that answers directly.</summary>
    Instruct,

    /// <summary>A chat model with a reasoning mode that thinks before it answers.</summary>
    Reasoning,
}

/// <summary>Progress of a model load. <see cref="Fraction"/> runs from 0 to 1; it stays at 0 while the runtime cannot report it.</summary>
public sealed record BrowserModelLoadProgress(double Fraction, string Message);

/// <summary>Limits for one generation. The Prompt API ignores <see cref="MaxTokens"/> and <see cref="Temperature"/>.</summary>
public sealed record GenerationOptions(int MaxTokens = 512, double Temperature = 0.7);

/// <summary>One message of a prompt. <see cref="Role"/> is "system", "user" or "assistant".</summary>
public sealed record PromptMessage(string Role, string Content);

/// <summary>
/// The base of every error the library raises on purpose. Its message is written for the visitor, so the UI can show it as
/// it is. Any other exception is a bug or an unexpected failure, and the UI does not show its message as a cause.
/// </summary>
public abstract class BrowserModelException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Thrown when a model cannot be loaded on this device: its runtime cannot run here, or it does not fit the memory.</summary>
public sealed class BrowserModelUnavailableException(string message) : BrowserModelException(message);

/// <summary>Thrown when a browser runtime fails: its module cannot load, a model cannot load or run, or the page has closed.</summary>
public sealed class BrowserRuntimeException(string message, Exception? inner = null) : BrowserModelException(message, inner);

/// <summary>Thrown when an OpenAI-compatible endpoint fails: it cannot be reached, timed out, answered with an error or sent an unreadable reply.</summary>
/// <param name="StatusCode">The HTTP status the endpoint answered with, or null when it did not answer.</param>
public sealed class EndpointException(string message, Exception? inner = null, int? statusCode = null) : BrowserModelException(message, inner)
{
    public int? StatusCode { get; } = statusCode;
}
