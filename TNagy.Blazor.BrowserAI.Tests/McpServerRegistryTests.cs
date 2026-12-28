using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Chat;
using TNagy.Blazor.BrowserAI.Mcp;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class McpServerRegistryTests
{
    private const string SearchTools = """
        {"tools":[{"name":"search","description":"Searches the docs.","inputSchema":{"type":"object","properties":{"q":{"type":"string"}}}}]}
        """;

    [TestMethod]
    public async Task AddAsync_ListsToolsAndSendsTheSessionAndTheKey()
    {
        var handler = new StubHandler(request => Rpc(request, StandardResult));
        var registry = new McpServerRegistry(new HttpClient(handler));

        var state = await registry.AddAsync("Docs", "https://docs.test/mcp", " secret ");

        Assert.IsNull(state.Error);
        Assert.AreEqual(1, state.Tools.Count);
        Assert.AreEqual("Docs_search", state.Tools[0].Name);
        StringAssert.Contains(state.Tools[0].Description, "Searches the docs.");
        StringAssert.Contains(state.Tools[0].ArgumentsSchema, "\"q\"");
        Assert.AreEqual("https://docs.test/mcp", state.Server.Url);

        // initialize has no session yet; every later request carries the session id and the key.
        Assert.AreEqual("initialize", MethodOf(handler.Bodies[0]));
        Assert.IsNull(Header(handler.Requests[0], "Mcp-Session-Id"));
        for (var i = 1; i < handler.Requests.Count; i++)
        {
            Assert.AreEqual("session-1", Header(handler.Requests[i], "Mcp-Session-Id"), $"request {i} carries the session");
            Assert.AreEqual("Bearer", handler.Requests[i].Headers.Authorization!.Scheme);
            Assert.AreEqual("secret", handler.Requests[i].Headers.Authorization!.Parameter, "the key is trimmed and sent");
        }

        CollectionAssert.AreEqual(
            new[] { "initialize", "notifications/initialized", "tools/list" },
            handler.Bodies.Select(MethodOf).ToArray());
    }

    [TestMethod]
    public async Task InvokeAsync_CallsTheToolWithItsArgumentsAndReturnsItsText()
    {
        var handler = new StubHandler(request => Rpc(request, StandardResult));
        var state = await new McpServerRegistry(new HttpClient(handler)).AddAsync("Docs", "https://docs.test/mcp", string.Empty);
        using var arguments = JsonDocument.Parse("""{"q":"cats"}""");

        var result = await state.Tools[0].InvokeAsync(arguments.RootElement, CancellationToken.None);

        Assert.AreEqual("42 results", result);
        var call = JsonNode.Parse(handler.Bodies.Last()!)!.AsObject();
        Assert.AreEqual("tools/call", call["method"]!.GetValue<string>());
        Assert.AreEqual("search", call["params"]!["name"]!.GetValue<string>(), "the server's own name is sent, not the chat's");
        Assert.AreEqual("cats", call["params"]!["arguments"]!["q"]!.GetValue<string>());
    }

    [TestMethod]
    public async Task InvokeAsync_ToolThatReportsAnErrorIsThrown()
    {
        var handler = new StubHandler(request => Rpc(request, (method, _) => method == "tools/call"
            ? JsonNode.Parse("""{"content":[{"type":"text","text":"Not allowed"}],"isError":true}""")
            : StandardResult(method, null)));
        var state = await new McpServerRegistry(new HttpClient(handler)).AddAsync("Docs", "https://docs.test/mcp", string.Empty);
        using var arguments = JsonDocument.Parse("{}");

        var error = await Assert.ThrowsAsync<Exception>(() => state.Tools[0].InvokeAsync(arguments.RootElement, CancellationToken.None));

        StringAssert.Contains(error.Message, "Not allowed");
    }

    [TestMethod]
    public async Task AddAsync_ReplyAsEventStream_IsRead()
    {
        // The stream carries a notification before the reply, which must be skipped.
        var stream = "event: message\ndata: {\"jsonrpc\":\"2.0\",\"method\":\"notifications/message\"}\n\n"
            + "event: message\r\ndata: {\"jsonrpc\":\"2.0\",\"id\":2,\"result\":" + SearchTools + "}\r\n\r\n";
        var handler = new StubHandler(request => Rpc(request, StandardResult, streamFor: "tools/list", stream: stream));
        var registry = new McpServerRegistry(new HttpClient(handler));

        var state = await registry.AddAsync("Docs", "https://docs.test/mcp", string.Empty);

        Assert.IsNull(state.Error);
        Assert.AreEqual("Docs_search", state.Tools.Single().Name);
    }

    [TestMethod]
    public async Task AddAsync_ServerAnswersHttpError_KeepsTheServerWithTheReason()
    {
        var registry = new McpServerRegistry(new HttpClient(new StubHandler(_ =>
            StubHandler.Json("{\"error\":\"no\"}", HttpStatusCode.Unauthorized))));

        var state = await registry.AddAsync("Docs", "https://docs.test/mcp", "wrong");

        Assert.AreEqual(1, registry.Servers.Count, "a failed connection is still listed, with its error");
        StringAssert.Contains(state.Error, "HTTP 401");
        Assert.AreEqual(0, state.Tools.Count);
        Assert.AreEqual(0, registry.Tools.Count);
    }

    [TestMethod]
    public async Task AddAsync_ReplyWithoutTheRequestId_IsReported()
    {
        var registry = new McpServerRegistry(new HttpClient(new StubHandler(_ =>
            StubHandler.Json("{\"jsonrpc\":\"2.0\",\"id\":99,\"result\":{}}"))));

        var state = await registry.AddAsync("Docs", "https://docs.test/mcp", string.Empty);

        Assert.AreEqual("The server's reply was not the reply to the request.", state.Error);
    }

    [TestMethod]
    public async Task AddAsync_AddressWithUserNameQueryOrFragment_IsRefused()
    {
        var registry = new McpServerRegistry(new HttpClient(new StubHandler(request => Rpc(request, StandardResult))));

        var userInfo = await Assert.ThrowsAsync<ArgumentException>(() => registry.AddAsync("x", "https://user:pass@docs.test/mcp", string.Empty));
        var query = await Assert.ThrowsAsync<ArgumentException>(() => registry.AddAsync("x", "https://docs.test/mcp?key=abc", string.Empty));
        var fragment = await Assert.ThrowsAsync<ArgumentException>(() => registry.AddAsync("x", "https://docs.test/mcp#tools", string.Empty));
        await Assert.ThrowsAsync<ArgumentException>(() => registry.AddAsync("x", "ftp://docs.test/mcp", string.Empty));

        StringAssert.Contains(userInfo.Message, "API key");
        StringAssert.Contains(query.Message, "query");
        StringAssert.Contains(fragment.Message, "fragment");
        Assert.AreEqual(0, registry.Servers.Count, "a refused address is not kept");
    }

    [TestMethod]
    public async Task AddAsync_ToolNamesAreUniqueAcrossServersAndUseOnlyLegalCharacters()
    {
        var registry = new McpServerRegistry(new HttpClient(new StubHandler(request => Rpc(request, StandardResult))));

        await registry.AddAsync("Docs", "https://one.test/mcp", string.Empty);
        await registry.AddAsync("Docs", "https://two.test/mcp", string.Empty);
        await registry.AddAsync("My Server!", "https://three.test/mcp", string.Empty);

        CollectionAssert.AreEqual(
            new[] { "Docs_search", "Docs_search_2", "My_Server__search" },
            registry.Tools.Select(tool => tool.Name).ToArray());
    }

    [TestMethod]
    public async Task AddAsync_FollowsTheCursorToTheLastPage()
    {
        var handler = new StubHandler(request => Rpc(request, (method, parameters) =>
        {
            if (method != "tools/list")
            {
                return StandardResult(method, parameters);
            }

            return parameters.ContainsKey("cursor")
                ? JsonNode.Parse("""{"tools":[{"name":"second","inputSchema":{"type":"object"}}]}""")
                : JsonNode.Parse("""{"tools":[{"name":"first"}],"nextCursor":"page-2"}""");
        }));

        var state = await new McpServerRegistry(new HttpClient(handler)).AddAsync("Docs", "https://docs.test/mcp", string.Empty);

        CollectionAssert.AreEqual(new[] { "Docs_first", "Docs_second" }, state.Tools.Select(tool => tool.Name).ToArray());
        Assert.AreEqual("page-2", JsonNode.Parse(handler.Bodies.Last()!)!["params"]!["cursor"]!.GetValue<string>());
    }

    [TestMethod]
    public async Task Remove_DropsTheServerAndItsToolsAndRaisesChanged()
    {
        var registry = new McpServerRegistry(new HttpClient(new StubHandler(request => Rpc(request, StandardResult))));
        var state = await registry.AddAsync("Docs", "https://docs.test/mcp", string.Empty);
        var changes = 0;
        registry.Changed += (_, _) => changes++;

        registry.Remove(state.Server.Id);

        Assert.AreEqual(0, registry.Servers.Count);
        Assert.AreEqual(0, registry.Tools.Count);
        Assert.AreEqual(1, changes);
    }

    // The fake server: answers each request with the result the handler gives for its method. A request without an id is a
    // notification and is answered 202 Accepted, as the specification asks.
    private static HttpResponseMessage Rpc(
        HttpRequestMessage request,
        Func<string, JsonObject, JsonNode?> handle,
        string? streamFor = null,
        string? stream = null)
    {
        var body = JsonNode.Parse(request.Content!.ReadAsStringAsync().Result)!.AsObject();
        var method = body["method"]!.GetValue<string>();
        if (body["id"] is null)
        {
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        }

        var parameters = body["params"]?.AsObject() ?? new JsonObject();
        if (method == streamFor && stream is not null)
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(stream, Encoding.UTF8, "text/event-stream"),
            };
        }

        var reply = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = body["id"]!.DeepClone(),
            ["result"] = handle(method, parameters),
        };
        var response = StubHandler.Json(reply.ToJsonString());
        if (method == "initialize")
        {
            response.Headers.Add("Mcp-Session-Id", "session-1");
        }

        return response;
    }

    private static JsonNode? StandardResult(string method, JsonObject? parameters) => method switch
    {
        "initialize" => JsonNode.Parse("""{"protocolVersion":"2025-06-18","capabilities":{"tools":{}},"serverInfo":{"name":"stub","version":"1"}}"""),
        "tools/list" => JsonNode.Parse(SearchTools),
        "tools/call" => JsonNode.Parse("""{"content":[{"type":"text","text":"42 results"}],"isError":false}"""),
        _ => null,
    };

    private static string MethodOf(string? body) => JsonNode.Parse(body!)!["method"]!.GetValue<string>();

    private static string? Header(HttpRequestMessage request, string name) =>
        request.Headers.TryGetValues(name, out var values) ? values.Single() : null;
}
