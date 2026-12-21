using System.Net.Http.Headers;
using System.Text.Json;
using TNagy.Blazor.BrowserAI.Models;

namespace TNagy.Blazor.BrowserAI.Runtime;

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
