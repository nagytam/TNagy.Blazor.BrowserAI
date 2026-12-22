using System.Net;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TNagy.Blazor.BrowserAI.Models;
using TNagy.Blazor.BrowserAI.Providers;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI.Tests;

[TestClass]
public class OpenAiEndpointRegistryTests
{
    [TestMethod]
    public async Task AddAsync_SendsTheKeyAsBearerAndListsSortedDistinctModels()
    {
        var handler = new StubHandler(_ => StubHandler.Json("{\"data\":[{\"id\":\"b-model\"},{\"id\":\"a-model\"},{\"id\":\"b-model\"}]}"));
        var registry = new OpenAiEndpointRegistry(new HttpClient(handler));

        var state = await registry.AddAsync("Local", "http://localhost:1234/v1/", " secret ");

        Assert.IsNull(state.Error);
        CollectionAssert.AreEqual(new[] { "a-model", "b-model" }, state.ModelIds.ToArray());
        var request = handler.Requests.Single();
        Assert.AreEqual("http://localhost:1234/v1/models", request.RequestUri!.AbsoluteUri);
        Assert.AreEqual("Bearer", request.Headers.Authorization!.Scheme);
        Assert.AreEqual("secret", request.Headers.Authorization.Parameter, "the key is trimmed and sent");
    }

    [TestMethod]
    public async Task AddAsync_EmptyName_UsesTheHostName()
    {
        var registry = new OpenAiEndpointRegistry(new HttpClient(new StubHandler(_ => StubHandler.Json("{\"data\":[]}"))));

        var state = await registry.AddAsync(" ", "https://api.example.test/v1", string.Empty);

        Assert.AreEqual("api.example.test", state.Endpoint.Name);
        Assert.AreEqual("https://api.example.test/v1", state.Endpoint.BaseUrl);
    }

    [TestMethod]
    public async Task AddAsync_HttpError_KeepsTheEndpointWithTheReason()
    {
        var registry = new OpenAiEndpointRegistry(new HttpClient(new StubHandler(_ =>
            StubHandler.Json("{\"error\":\"bad key\"}", HttpStatusCode.Unauthorized))));

        var state = await registry.AddAsync("Remote", "https://api.example.test/v1", "wrong");

        Assert.AreEqual(1, registry.Endpoints.Count, "a failed listing is still listed, with its error");
        StringAssert.Contains(state.Error, "HTTP 401");
        Assert.AreEqual(0, state.ModelIds.Count);
    }

    [TestMethod]
    public async Task AddAsync_ReplyNotInTheOpenAiFormat_ReportsIt()
    {
        var registry = new OpenAiEndpointRegistry(new HttpClient(new StubHandler(_ => StubHandler.Json("{\"models\":[]}"))));

        var state = await registry.AddAsync("Odd", "https://api.example.test/v1", string.Empty);

        Assert.AreEqual("The endpoint did not return a model list in the OpenAI format.", state.Error);
    }

    [TestMethod]
    public async Task AddAsync_InvalidAddress_ThrowsArgumentException()
    {
        var registry = new OpenAiEndpointRegistry(new HttpClient(new StubHandler(_ => StubHandler.Json("{\"data\":[]}"))));

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => registry.AddAsync("x", "ftp://example.test/v1", string.Empty));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => registry.AddAsync("x", "not a url", string.Empty));
        Assert.AreEqual(0, registry.Endpoints.Count);
    }

    [TestMethod]
    public async Task AddAsync_AddressWithUserNameOrPassword_IsRefused()
    {
        var registry = new OpenAiEndpointRegistry(new HttpClient(new StubHandler(_ => StubHandler.Json("{\"data\":[]}"))));

        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            registry.AddAsync("x", "https://user:pass@example.test/v1", string.Empty));

        StringAssert.Contains(error.Message, "API key");
        Assert.AreEqual(0, registry.Endpoints.Count, "the address is not kept");
    }

    [TestMethod]
    public async Task AddAsync_AddressWithQueryOrFragment_IsRefused()
    {
        var registry = new OpenAiEndpointRegistry(new HttpClient(new StubHandler(_ => StubHandler.Json("{\"data\":[]}"))));

        var query = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            registry.AddAsync("x", "https://example.test/v1?key=abc", string.Empty));
        var fragment = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            registry.AddAsync("x", "https://example.test/v1#models", string.Empty));

        StringAssert.Contains(query.Message, "query");
        StringAssert.Contains(fragment.Message, "fragment");
        Assert.AreEqual(0, registry.Endpoints.Count, "the address is not kept");
    }

    [TestMethod]
    public async Task RefreshAsync_ListsSeveralEndpointsAndOneFailureDoesNotStopTheOthers()
    {
        var handler = new StubHandler(request => request.RequestUri!.Host == "bad.test"
            ? new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("down") }
            : StubHandler.Json("{\"data\":[{\"id\":\"good-model\"}]}"));
        var registry = new OpenAiEndpointRegistry(new HttpClient(handler));
        await registry.AddAsync("Good", "https://good.test/v1", string.Empty);
        await registry.AddAsync("Bad", "https://bad.test/v1", string.Empty);

        await registry.RefreshAsync();

        var states = registry.Endpoints;
        Assert.AreEqual("good-model", states.Single(state => state.Endpoint.Name == "Good").ModelIds.Single());
        Assert.IsNotNull(states.Single(state => state.Endpoint.Name == "Bad").Error);
    }

    [TestMethod]
    public async Task RefreshAsync_RaisesChangedSoThePickersReadTheNewList()
    {
        var reply = "{\"data\":[{\"id\":\"one\"}]}";
        var registry = new OpenAiEndpointRegistry(new HttpClient(new StubHandler(_ => StubHandler.Json(reply))));
        await registry.AddAsync("A", "https://a.test/v1", string.Empty);
        var changes = 0;
        registry.Changed += (_, _) => changes++;

        await registry.RefreshAsync();

        Assert.AreEqual(1, changes);
    }

    [TestMethod]
    public async Task Remove_RaisesChangedOnlyWhenAnEndpointWasRemoved()
    {
        var registry = new OpenAiEndpointRegistry(new HttpClient(new StubHandler(_ => StubHandler.Json("{\"data\":[]}"))));
        var state = await registry.AddAsync("A", "https://a.test/v1", string.Empty);
        var changes = 0;
        registry.Changed += (_, _) => changes++;

        registry.Remove("no-such-endpoint");
        Assert.AreEqual(0, changes);

        registry.Remove(state.Endpoint.Id);
        Assert.AreEqual(1, changes);
        Assert.AreEqual(0, registry.Endpoints.Count);
    }

    [TestMethod]
    public async Task EndpointModel_LoadedThroughTheService_AnswersThroughChatCompletions()
    {
        var handler = new StubHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/chat/completions", StringComparison.Ordinal)
            ? StubHandler.Json("{\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"hello back\"}}]}")
            : StubHandler.Json("{\"data\":[{\"id\":\"chat-1\"}]}"));
        var http = new HttpClient(handler);
        var registry = new OpenAiEndpointRegistry(http);
        var endpoint = (await registry.AddAsync("Remote", "https://api.example.test/v1", "key")).Endpoint;
        var service = TestServices.CreateWithHttp(new FakeBrowserRuntime(), registry, http);

        var model = await service.LoadAsync(endpoint.Id + "/chat-1");
        var reply = await model.GenerateAsync([new PromptMessage("user", "hi")], new GenerationOptions());

        Assert.AreEqual("hello back", reply);
        Assert.AreEqual(1, service.Loaded.Count, "an endpoint model holds no browser slot, and it is the only model loaded");
        var chat = handler.Requests.Last();
        Assert.AreEqual(HttpMethod.Post, chat.Method);
        Assert.AreEqual("Bearer", chat.Headers.Authorization!.Scheme);
        using var body = JsonDocument.Parse(handler.Bodies.Last()!);
        Assert.AreEqual("chat-1", body.RootElement.GetProperty("model").GetString());
        Assert.AreEqual("hi", body.RootElement.GetProperty("messages")[0].GetProperty("content").GetString());
    }

    [TestMethod]
    public async Task EndpointModel_ErrorAnswer_ThrowsEndpointExceptionWithTheStatus()
    {
        var http = new HttpClient(new StubHandler(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/chat/completions", StringComparison.Ordinal)
                ? StubHandler.Json("{\"error\":\"overloaded\"}", HttpStatusCode.ServiceUnavailable)
                : StubHandler.Json("{\"data\":[{\"id\":\"chat-1\"}]}")));
        var registry = new OpenAiEndpointRegistry(http);
        var endpoint = (await registry.AddAsync("Remote", "https://api.example.test/v1", string.Empty)).Endpoint;
        var service = TestServices.CreateWithHttp(new FakeBrowserRuntime(), registry, http);
        var model = await service.LoadAsync(endpoint.Id + "/chat-1");

        var error = await Assert.ThrowsExactlyAsync<EndpointException>(() =>
            model.GenerateAsync([new PromptMessage("user", "hi")], new GenerationOptions()));

        Assert.AreEqual(503, error.StatusCode);
        StringAssert.Contains(error.Message, "HTTP 503");
    }

    [TestMethod]
    public async Task EndpointTurnedOffByTheApp_IsListedAsUnavailable()
    {
        var registry = new OpenAiEndpointRegistry(new HttpClient(new StubHandler(_ => StubHandler.Json("{\"data\":[{\"id\":\"m\"}]}"))));
        await registry.AddAsync("Remote", "https://api.example.test/v1", string.Empty);
        var service = TestServices.Create(new FakeBrowserRuntime(), registry, options => options.RuntimeEnabled[OpenAiRuntimes.Id] = false);

        var listing = (await service.GetModelsAsync()).Single();

        Assert.IsFalse(listing.IsRunnable);
        Assert.AreEqual("Turned off in this app's configuration.", listing.Reason);
    }
}
