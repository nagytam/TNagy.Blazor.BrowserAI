using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TNagy.Blazor.BrowserAI.Chat;

/// <summary>A tool call found in a model reply. <see cref="Error"/> is set when the block could not be read.</summary>
public sealed record ParsedToolCall(string? Name, string ArgumentsJson, string? Error);

/// <summary>A model reply split into the visible text and the tool calls it made.</summary>
public sealed record ParsedReply(string Text, IReadOnlyList<ParsedToolCall> Calls);

/// <summary>
/// The text form of tool use. The model writes a tool_call block, the app runs the tool and answers with a tool_result block.
/// Every runtime works this way, so tool use does not depend on a runtime's own tool API.
/// </summary>
public static partial class ToolCallProtocol
{
    [GeneratedRegex(@"<tool_call>(.*?)</tool_call>", RegexOptions.Singleline)]
    private static partial Regex ToolCallBlock();

    // Any opening or closing tool_result tag in a tool's output, in any letter case.
    [GeneratedRegex(@"<(?=/?tool_result)", RegexOptions.IgnoreCase)]
    private static partial Regex ToolResultTag();

    public static ParsedReply Parse(string reply)
    {
        var blocks = ToolCallBlock().Matches(reply);
        var text = ToolCallBlock().Replace(reply, string.Empty).Trim();
        var calls = new List<ParsedToolCall>(blocks.Count);
        foreach (Match block in blocks)
        {
            calls.Add(ReadCall(block.Groups[1].Value));
        }

        return new ParsedReply(text, calls);
    }

    public static string FormatCall(string name, string argumentsJson) =>
        "<tool_call>{\"name\":" + JsonSerializer.Serialize(name) + ",\"arguments\":" + argumentsJson + "}</tool_call>";

    // The name is the model's own text when the call named no known tool, so it is escaped before it goes into the attribute.
    // The result is a tool's output, which can contain anything, including a tool_result tag that would close the block early.
    // Those tags are escaped; the rest of the text is left as it is, so the model reads the output unchanged.
    public static string FormatResult(ToolInvocation invocation) =>
        "<tool_result name=\"" + SecurityElement.Escape(invocation.Name) + "\"" + (invocation.IsError ? " error=\"true\"" : string.Empty) + ">\n"
        + ToolResultTag().Replace(invocation.Result, "&lt;") + "\n</tool_result>";

    /// <summary>The system-prompt text that teaches the model the protocol and lists the tools.</summary>
    public static string Instructions(IEnumerable<IBrowserTool> tools)
    {
        var builder = new StringBuilder();
        builder.AppendLine("You can call tools. To call one, reply with only tool call blocks in this exact form:");
        builder.AppendLine("<tool_call>{\"name\": \"TOOL_NAME\", \"arguments\": {...}}</tool_call>");
        builder.AppendLine("The app runs the tool and sends its output back in a <tool_result> block. Then answer the visitor in plain text. Call a tool only when you need it.");
        builder.AppendLine("Available tools:");
        foreach (var tool in tools)
        {
            builder.AppendLine($"- {tool.Name}: {tool.Description} Arguments schema: {tool.ArgumentsSchema}");
        }

        return builder.ToString().TrimEnd();
    }

    private static ParsedToolCall ReadCall(string block)
    {
        var json = StripFence(block.Trim());
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("name", out var name)
                || name.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(name.GetString()))
            {
                return new ParsedToolCall(null, "{}", "The tool call has no \"name\" string.");
            }

            // An empty name is refused here, so it is never looked up as a tool or shown as the name of one.
            var toolName = name.GetString();
            if (!root.TryGetProperty("arguments", out var arguments))
            {
                return new ParsedToolCall(toolName, "{}", null);
            }

            if (arguments.ValueKind != JsonValueKind.Object)
            {
                return new ParsedToolCall(null, "{}", "The tool call's \"arguments\" must be an object.");
            }

            return new ParsedToolCall(toolName, arguments.GetRawText(), null);
        }
        catch (JsonException exception)
        {
            return new ParsedToolCall(null, "{}", "The tool call is not valid JSON: " + exception.Message);
        }
    }

    // Small models often wrap the block in a Markdown code fence; the fence is not part of the call.
    private static string StripFence(string text)
    {
        if (!text.StartsWith("```", StringComparison.Ordinal))
        {
            return text;
        }

        var inner = text.Trim('`').Trim();
        return inner.StartsWith("json", StringComparison.OrdinalIgnoreCase) ? inner[4..].Trim() : inner;
    }
}
