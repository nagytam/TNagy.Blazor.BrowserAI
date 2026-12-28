using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TNagy.Blazor.BrowserAI.Chat;

namespace TNagy.Blazor.BrowserAI.Mcp;

/// <summary>A failure the MCP server reported, or a reply that is not valid MCP. Its message is shown to the visitor.</summary>
internal sealed class McpProtocolException(string message) : Exception(message);

/// <summary>A tool as the server listed it, before it is offered to the chat.</summary>
internal sealed record McpToolInfo(string Name, string Description, string InputSchema);

/// <summary>
/// A JSON-RPC client for one MCP server over Streamable HTTP (protocol 2025-06-18). Each message is one POST. The server answers
/// with JSON or with a server-sent event stream, and may return an Mcp-Session-Id that the later messages send back.
/// </summary>
internal sealed class McpConnection(HttpClient http, string url, string apiKey)
{
    internal const string ProtocolVersion = "2025-06-18";

    // A listing that keeps returning a cursor is stopped here, so a faulty server cannot loop the connection forever.
    private const int MaxPages = 50;

    // A tool result goes into the prompt, so a large one is cut. The model sees that it was cut.
    internal const int MaxResultCharacters = 8000;

    private int _nextId;
    private string? _sessionId;
    private bool _initialized;

    /// <summary>Starts the session: the initialize request, then the initialized notification.</summary>
    public async Task InitializeAsync(CancellationToken ct)
    {
        var parameters = new JsonObject
        {
            ["protocolVersion"] = ProtocolVersion,
            ["capabilities"] = new JsonObject(),
            ["clientInfo"] = new JsonObject
            {
                ["name"] = "TNagy.Blazor.BrowserAI",
                ["version"] = typeof(McpConnection).Assembly.GetName().Version?.ToString(3) ?? "0.0.0",
            },
        };
        await RequestAsync("initialize", parameters, ct);
        _initialized = true;

        // The notification has no id and no reply body: the server answers 202 Accepted.
        using var response = await PostAsync(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/initialized" }, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw await HttpFailureAsync(response, ct);
        }
    }

    /// <summary>Lists every tool, following the pages the server returns.</summary>
    public async Task<IReadOnlyList<McpToolInfo>> ListToolsAsync(CancellationToken ct)
    {
        var tools = new List<McpToolInfo>();
        string? cursor = null;
        for (var page = 0; page < MaxPages; page++)
        {
            var parameters = new JsonObject();
            if (cursor is not null)
            {
                parameters["cursor"] = cursor;
            }

            var result = await RequestAsync("tools/list", parameters, ct);
            if (result.TryGetProperty("tools", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in items.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object
                        || !item.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String
                        || string.IsNullOrWhiteSpace(name.GetString()))
                    {
                        continue;
                    }

                    var description = item.TryGetProperty("description", out var text) && text.ValueKind == JsonValueKind.String
                        ? text.GetString() ?? string.Empty
                        : string.Empty;
                    var schema = item.TryGetProperty("inputSchema", out var inputSchema) && inputSchema.ValueKind == JsonValueKind.Object
                        ? inputSchema.GetRawText()
                        : """{"type":"object","properties":{}}""";
                    tools.Add(new McpToolInfo(name.GetString()!, description, schema));
                }
            }

            cursor = result.TryGetProperty("nextCursor", out var next) && next.ValueKind == JsonValueKind.String ? next.GetString() : null;
            if (string.IsNullOrEmpty(cursor))
            {
                return tools;
            }
        }

        throw new McpProtocolException($"The server listed its tools on more than {MaxPages} pages.");
    }

    /// <summary>Calls a tool and returns its text content. A tool that reports an error is thrown, so the model sees the failure.</summary>
    public async Task<string> CallToolAsync(string toolName, string argumentsJson, CancellationToken ct)
    {
        var arguments = JsonNode.Parse(argumentsJson) ?? new JsonObject();
        var result = await RequestAsync("tools/call", new JsonObject { ["name"] = toolName, ["arguments"] = arguments }, ct);
        var text = ReadContentText(result);
        if (result.TryGetProperty("isError", out var isError) && isError.ValueKind == JsonValueKind.True)
        {
            throw new McpProtocolException(text.Length > 0 ? text : "The MCP tool reported an error.");
        }

        return text.Length <= MaxResultCharacters ? text : text[..MaxResultCharacters] + "… [cut: the result is longer]";
    }

    private async Task<JsonElement> RequestAsync(string method, JsonObject parameters, CancellationToken ct)
    {
        var id = Interlocked.Increment(ref _nextId);
        var body = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters };
        using var response = await PostAsync(body, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw await HttpFailureAsync(response, ct);
        }

        var message = await ReadReplyAsync(response, id, ct);
        if (message.TryGetProperty("error", out var error))
        {
            var text = error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var messageText)
                && messageText.ValueKind == JsonValueKind.String
                    ? messageText.GetString()
                    : null;
            throw new McpProtocolException("The server refused the request: " + (text ?? error.GetRawText()));
        }

        if (!message.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Object)
        {
            throw new McpProtocolException("The server's reply had no result.");
        }

        return result;
    }

    private async Task<HttpResponseMessage> PostAsync(JsonObject body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        // The session id comes back from the server when it has one. The version header is sent once the session is initialized.
        if (_sessionId is not null)
        {
            request.Headers.Add("Mcp-Session-Id", _sessionId);
        }

        if (_initialized)
        {
            request.Headers.Add("MCP-Protocol-Version", ProtocolVersion);
        }

        if (apiKey.Length > 0)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }

        var response = await http.SendAsync(request, ct);
        if (response.Headers.TryGetValues("Mcp-Session-Id", out var sessionIds) && sessionIds.FirstOrDefault() is { Length: > 0 } sessionId)
        {
            _sessionId = sessionId;
        }

        return response;
    }

    // A reply is JSON, or an event stream whose messages may include requests and notifications from the server. The reply to
    // this request is the message with its id.
    private static async Task<JsonElement> ReadReplyAsync(HttpResponseMessage response, int id, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
        {
            foreach (var data in SseData(text))
            {
                using var document = JsonDocument.Parse(data);
                if (IsReplyTo(document.RootElement, id))
                {
                    return document.RootElement.Clone();
                }
            }

            throw new McpProtocolException("The server's event stream did not contain the reply.");
        }

        using var json = JsonDocument.Parse(text);
        if (!IsReplyTo(json.RootElement, id))
        {
            throw new McpProtocolException("The server's reply was not the reply to the request.");
        }

        return json.RootElement.Clone();
    }

    private static bool IsReplyTo(JsonElement message, int id) =>
        message.ValueKind == JsonValueKind.Object
        && message.TryGetProperty("id", out var replyId) && replyId.ValueKind == JsonValueKind.Number
        && replyId.TryGetInt32(out var value) && value == id;

    /// <summary>The data of each event in an event stream. An event ends with a blank line.</summary>
    internal static IEnumerable<string> SseData(string stream)
    {
        var data = new StringBuilder();
        foreach (var rawLine in stream.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.Length == 0)
            {
                if (data.Length > 0)
                {
                    yield return data.ToString();
                    data.Clear();
                }

                continue;
            }

            if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                var value = line[5..];
                if (value.StartsWith(' '))
                {
                    value = value[1..];
                }

                if (data.Length > 0)
                {
                    data.Append('\n');
                }

                data.Append(value);
            }
        }

        if (data.Length > 0)
        {
            yield return data.ToString();
        }
    }

    private static string ReadContentText(JsonElement result)
    {
        if (!result.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
        {
            return string.Empty;
        }

        var parts = new List<string>();
        foreach (var item in content.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("type", out var type))
            {
                continue;
            }

            if (type.GetString() == "text" && item.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
            {
                parts.Add(text.GetString() ?? string.Empty);
            }
            else
            {
                // Images, audio and resources are not passed to the text model. The model is told what was left out.
                parts.Add($"[{type.GetString() ?? "unknown"} content not shown]");
            }
        }

        return string.Join("\n", parts);
    }

    private static async Task<McpProtocolException> HttpFailureAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var body = await response.Content.ReadAsStringAsync(ct);
        return new McpProtocolException($"The server answered HTTP {(int)response.StatusCode}: {Excerpt(body)}");
    }

    internal static string Excerpt(string body) => body.Length <= 200 ? body : body[..200] + "…";
}

/// <summary>A chat tool that calls one tool of an MCP server.</summary>
internal sealed class McpToolAdapter(McpConnection connection, string name, string remoteName, string description, string schema) : IBrowserTool
{
    public string Name { get; } = name;

    public string Description { get; } = description;

    public string ArgumentsSchema { get; } = schema;

    public Task<string> InvokeAsync(JsonElement arguments, CancellationToken ct)
    {
        // The arguments are copied to text here, before the caller disposes the document they belong to.
        var json = arguments.ValueKind == JsonValueKind.Undefined ? "{}" : arguments.GetRawText();
        return connection.CallToolAsync(remoteName, json, ct);
    }
}
