using System.Text.Json;

namespace TNagy.Blazor.BrowserAI.Chat;

public enum ChatRole
{
    User,
    Assistant,
}

/// <summary>One tool call the model made, and what the tool returned.</summary>
public sealed record ToolInvocation(string Name, string ArgumentsJson, string Result, bool IsError);

/// <summary>
/// A message of the visible conversation. An assistant message may carry the tool calls that came before its answer; the
/// tool results are part of the same record. Error messages are shown to the visitor but are not sent back to the model.
/// </summary>
public sealed record ChatMessage(ChatRole Role, string Text, IReadOnlyList<ToolInvocation>? ToolCalls = null, bool IsError = false);

/// <summary>A tool the model can call. Implementations must not block; they run on the server in Blazor Server apps.</summary>
public interface IBrowserTool
{
    /// <summary>The name the model uses in a call. Use letters, digits and underscores.</summary>
    string Name { get; }

    string Description { get; }

    /// <summary>A JSON Schema, as JSON text, for the arguments object.</summary>
    string ArgumentsSchema { get; }

    /// <summary>Runs the tool and returns its result as text. Throw to report a failure to the model.</summary>
    Task<string> InvokeAsync(JsonElement arguments, CancellationToken ct);
}

/// <summary>Returns the current date and time. In a Blazor Server app this is the server's clock, not the visitor's.</summary>
public sealed class CurrentTimeTool : IBrowserTool
{
    public string Name => "current_time";

    public string Description => "Returns the current date and time in ISO 8601 format, with the UTC offset. Use it for questions about the current date or time.";

    public string ArgumentsSchema => """{"type":"object","properties":{},"required":[]}""";

    public Task<string> InvokeAsync(JsonElement arguments, CancellationToken ct) =>
        Task.FromResult(DateTimeOffset.Now.ToString("o", System.Globalization.CultureInfo.InvariantCulture));
}
