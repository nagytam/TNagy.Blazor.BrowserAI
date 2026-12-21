using System.Text.Json;
using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Chat;

/// <summary>
/// A conversation with a loaded model. Each send runs the model. When the reply asks for tools, the session runs them, adds
/// their results to the prompt and asks again, for at most <paramref name="maxToolSteps"/> rounds. The history lives in
/// memory and is sent with every prompt. Tool names must be unique.
/// </summary>
public sealed class BrowserChatSession(IBrowserModelInstance model, IReadOnlyList<IBrowserTool> tools, string? systemPrompt = null, int maxToolSteps = 4)
{
    private readonly List<ChatMessage> _messages = [];
    private readonly Dictionary<string, IBrowserTool> _toolsByName = tools.ToDictionary(tool => tool.Name, StringComparer.Ordinal);

    public IBrowserModelInstance Model => model;

    public IReadOnlyList<ChatMessage> Messages => _messages;

    /// <summary>Raised whenever a message is added or the conversation is cleared.</summary>
    public event EventHandler? Changed;

    /// <summary>Sends the visitor's text and returns the model's final answer. Cancelling interrupts the answer in progress.</summary>
    public async Task<ChatMessage> SendAsync(string text, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        Add(new ChatMessage(ChatRole.User, text.Trim()));

        var round = 0;
        while (true)
        {
            var reply = await model.GenerateAsync(BuildPrompt(), new GenerationOptions(), ct);
            var parsed = ToolCallProtocol.Parse(reply);
            if (parsed.Calls.Count == 0)
            {
                return Add(new ChatMessage(ChatRole.Assistant, parsed.Text));
            }

            if (round >= maxToolSteps)
            {
                return Add(new ChatMessage(
                    ChatRole.Assistant,
                    $"The model still asked for tools after {maxToolSteps} rounds, so the conversation stopped here.",
                    IsError: true));
            }

            var invocations = new List<ToolInvocation>(parsed.Calls.Count);
            foreach (var call in parsed.Calls)
            {
                invocations.Add(await RunAsync(call, ct));
            }

            Add(new ChatMessage(ChatRole.Assistant, parsed.Text, invocations));
            round++;
        }
    }

    public void Clear()
    {
        _messages.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private ChatMessage Add(ChatMessage message)
    {
        _messages.Add(message);
        Changed?.Invoke(this, EventArgs.Empty);
        return message;
    }

    private List<PromptMessage> BuildPrompt()
    {
        var prompt = new List<PromptMessage>();
        var system = string.Join(
            "\n\n",
            new[] { systemPrompt, tools.Count > 0 ? ToolCallProtocol.Instructions(tools) : null }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
        if (system.Length > 0)
        {
            prompt.Add(new PromptMessage("system", system));
        }

        foreach (var message in _messages.Where(message => !message.IsError))
        {
            if (message.Role == ChatRole.User)
            {
                prompt.Add(new PromptMessage("user", message.Text));
                continue;
            }

            var calls = message.ToolCalls ?? Array.Empty<ToolInvocation>();
            var calledText = string.Join("\n", calls.Select(call => ToolCallProtocol.FormatCall(call.Name, call.ArgumentsJson)));
            prompt.Add(new PromptMessage("assistant", string.Join("\n", new[] { message.Text, calledText }.Where(part => part.Length > 0))));
            prompt.AddRange(calls.Select(call => new PromptMessage("user", ToolCallProtocol.FormatResult(call))));
        }

        return prompt;
    }

    private async Task<ToolInvocation> RunAsync(ParsedToolCall call, CancellationToken ct)
    {
        var name = call.Name ?? "(unnamed)";
        if (call.Error is not null)
        {
            return new ToolInvocation(name, call.ArgumentsJson, call.Error, IsError: true);
        }

        if (!_toolsByName.TryGetValue(name, out var tool))
        {
            var known = string.Join(", ", _toolsByName.Keys);
            return new ToolInvocation(name, call.ArgumentsJson, $"Unknown tool: {name}. Available tools: {known}.", IsError: true);
        }

        try
        {
            using var document = JsonDocument.Parse(call.ArgumentsJson);
            var result = await tool.InvokeAsync(document.RootElement, ct);
            return new ToolInvocation(name, call.ArgumentsJson, result, IsError: false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failing tool is reported to the model, which can then answer without it or try again.
            return new ToolInvocation(name, call.ArgumentsJson, exception.Message, IsError: true);
        }
    }
}
