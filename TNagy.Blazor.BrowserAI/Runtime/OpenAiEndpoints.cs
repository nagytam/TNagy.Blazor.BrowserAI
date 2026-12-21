using System.Net.Http.Headers;
using System.Text.Json;
using TNagy.Blazor.BrowserAI.Models;

namespace TNagy.Blazor.BrowserAI.Runtime;

/// <summary>The runtime id of models served by OpenAI-compatible endpoints.</summary>
public static class OpenAiRuntimes
{
    public const string Id = "openai";
}

/// <summary>An OpenAI-compatible endpoint the visitor added. The API key is not part of this record.</summary>
/// <param name="BaseUrl">The address up to the API version, such as https://api.openai.com/v1. The library appends /models and /chat/completions.</param>
public sealed record OpenAiEndpoint(string Id, string Name, string BaseUrl);

/// <param name="ModelIds">The model ids the endpoint listed. Empty when the listing failed.</param>
/// <param name="Error">Why the listing failed, or null when it worked.</param>
public sealed record OpenAiEndpointState(OpenAiEndpoint Endpoint, IReadOnlyList<string> ModelIds, string? Error);

/// <summary>The OpenAI-compatible endpoints of this session, and the models each one lists.</summary>
public interface IOpenAiEndpoints
{
    IReadOnlyList<OpenAiEndpointState> Endpoints { get; }

    /// <summary>Raised when an endpoint is added or removed.</summary>
    event EventHandler? Changed;

    /// <summary>
    /// Adds an endpoint and lists its models. The key is kept in memory for this session only. Throws ArgumentException for an
    /// address that is not http or https. A listing failure is kept in the state's Error rather than thrown.
    /// </summary>
    Task<OpenAiEndpointState> AddAsync(string name, string baseUrl, string apiKey, CancellationToken ct = default);

    /// <summary>Lists the models of every endpoint again.</summary>
    Task RefreshAsync(CancellationToken ct = default);

    void Remove(string endpointId);

    /// <summary>The key of an endpoint, or null when it has none.</summary>
    string? ApiKeyOf(string endpointId);
}

/// <summary>Keeps the endpoints in memory and lists their models through the browser's fetch.</summary>
/// <remarks>
/// The endpoint must allow browser requests from this origin (CORS). A key in the Authorization header makes the browser send a
/// preflight request, which the endpoint must answer.
/// </remarks>
public sealed class OpenAiEndpointRegistry(HttpClient http) : IOpenAiEndpoints
{
    // _lock guards the list only. It is never held across an await: a refresh works on a snapshot, so an endpoint added or
    // removed while a listing is in flight cannot break the enumeration.
    private readonly object _lock = new();
    private readonly List<Entry> _entries = [];

    public IReadOnlyList<OpenAiEndpointState> Endpoints => Snapshot().Select(entry => entry.State).ToList();

    public event EventHandler? Changed;

    public async Task<OpenAiEndpointState> AddAsync(string name, string baseUrl, string apiKey, CancellationToken ct = default)
    {
        var address = ParseBaseUrl(baseUrl);
        var endpoint = new OpenAiEndpoint(Guid.NewGuid().ToString("N"), string.IsNullOrWhiteSpace(name) ? address.Host : name.Trim(), address.AbsoluteUri.TrimEnd('/'));
        var entry = new Entry(endpoint, apiKey.Trim());
        lock (_lock)
        {
            _entries.Add(entry);
        }

        try
        {
            await ListModelsAsync(entry, ct);
        }
        catch (OperationCanceledException)
        {
            // A cancelled add must not leave a half-listed endpoint behind.
            Forget(entry);
            throw;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return entry.State;
    }

    public async Task RefreshAsync(CancellationToken ct = default)
    {
        foreach (var entry in Snapshot())
        {
            await ListModelsAsync(entry, ct);
        }
    }

    public void Remove(string endpointId)
    {
        bool removed;
        lock (_lock)
        {
            removed = _entries.RemoveAll(entry => entry.Endpoint.Id == endpointId) > 0;
        }

        if (removed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public string? ApiKeyOf(string endpointId) =>
        Snapshot().FirstOrDefault(entry => entry.Endpoint.Id == endpointId)?.ApiKey is { Length: > 0 } key ? key : null;

    private List<Entry> Snapshot()
    {
        lock (_lock)
        {
            return _entries.ToList();
        }
    }

    private void Forget(Entry entry)
    {
        lock (_lock)
        {
            _entries.Remove(entry);
        }
    }

    private static Uri ParseBaseUrl(string baseUrl)
    {
        if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            throw new ArgumentException("The base URL must be an absolute http or https address, such as https://api.openai.com/v1.");
        }

        return uri;
    }

    private async Task ListModelsAsync(Entry entry, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, entry.Endpoint.BaseUrl + "/models");
        if (entry.ApiKey.Length > 0)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", entry.ApiKey);
        }

        try
        {
            using var response = await http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                entry.Fail($"The endpoint answered HTTP {(int)response.StatusCode}: {Excerpt(body)}");
                return;
            }

            entry.Succeed(ReadModelIds(body));
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            // HttpClient raises TaskCanceledException for its own timeout, which is not a cancellation by the caller.
            entry.Fail("The endpoint did not answer in time.");
        }
        catch (HttpRequestException exception)
        {
            entry.Fail("The endpoint could not be reached. Check the address, and that it allows requests from this site (CORS). " + exception.Message);
        }
        catch (JsonException)
        {
            entry.Fail("The endpoint did not return a model list in the OpenAI format.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Not expected, but the endpoint must show as failed rather than as an empty, available list.
            entry.Fail("Listing the models failed unexpectedly: " + exception.Message);
        }
    }

    // The OpenAI list format: { "data": [ { "id": "..." }, ... ] }.
    private static IReadOnlyList<string> ReadModelIds(string body)
    {
        using var document = JsonDocument.Parse(body);
        if (!document.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("The model list has no data array.");
        }

        return data.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.Object
                && item.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
            .Select(item => item.GetProperty("id").GetString()!)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    internal static string Excerpt(string body) => body.Length <= 200 ? body : body[..200] + "…";

    private sealed class Entry(OpenAiEndpoint endpoint, string apiKey)
    {
        // A listing writes the result while the UI reads it, so the result is read and written under one lock.
        private readonly object _lock = new();
        private IReadOnlyList<string> _modelIds = [];
        private string? _error;

        public OpenAiEndpoint Endpoint { get; } = endpoint;

        public string ApiKey { get; } = apiKey;

        public OpenAiEndpointState State
        {
            get
            {
                lock (_lock)
                {
                    return new OpenAiEndpointState(Endpoint, _modelIds, _error);
                }
            }
        }

        public void Succeed(IReadOnlyList<string> modelIds)
        {
            lock (_lock)
            {
                _modelIds = modelIds;
                _error = null;
            }
        }

        public void Fail(string error)
        {
            lock (_lock)
            {
                _modelIds = [];
                _error = error;
            }
        }
    }
}

/// <summary>A model served by an OpenAI-compatible endpoint. Each answer is one POST to /chat/completions.</summary>
internal sealed class OpenAiModelInstance(BrowserModelDescriptor model, BrowserModelCapabilities capabilities, HttpClient http, string baseUrl, string apiKey, string modelId) : IBrowserModelInstance
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public BrowserModelDescriptor Model { get; } = model;

    public BrowserModelCapabilities Capabilities { get; } = capabilities;

    public async Task<string> GenerateAsync(IReadOnlyList<PromptMessage> messages, GenerationOptions options, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            // Only the model and the messages are sent. Token limits and temperature are left to the endpoint, because some
            // models reject the parameters that older ones accept.
            var payload = new
            {
                model = modelId,
                messages = messages.Select(message => new { role = message.Role, content = message.Content }),
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, baseUrl + "/chat/completions")
            {
                Content = System.Net.Http.Json.JsonContent.Create(payload),
            };
            if (apiKey.Length > 0)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            }

            using var response = await http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                throw new EndpointException(
                    $"The endpoint answered HTTP {(int)response.StatusCode}: {OpenAiEndpointRegistry.Excerpt(body)}",
                    statusCode: (int)response.StatusCode);
            }

            return ReadReply(body);
        }
        catch (TaskCanceledException exception) when (!ct.IsCancellationRequested)
        {
            throw new EndpointException("The endpoint did not answer in time.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw new EndpointException("The endpoint could not be reached. " + exception.Message, exception);
        }
        catch (JsonException exception)
        {
            throw new EndpointException("The endpoint's reply was not in the OpenAI format.", exception);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static string ReadReply(string body)
    {
        using var document = JsonDocument.Parse(body);
        if (document.RootElement.TryGetProperty("choices", out var choices)
            && choices.ValueKind == JsonValueKind.Array
            && choices.GetArrayLength() > 0
            && choices[0].ValueKind == JsonValueKind.Object
            && choices[0].TryGetProperty("message", out var message)
            && message.ValueKind == JsonValueKind.Object
            && message.TryGetProperty("content", out var content)
            && content.ValueKind == JsonValueKind.String)
        {
            return content.GetString() ?? string.Empty;
        }

        throw new EndpointException("The endpoint's reply had no message text.");
    }
}
