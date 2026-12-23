using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using TWAIHub.Contracts;
using TWAIHub.Core;

namespace TWAIHub.Providers;

// Native Anthropic Messages API (BYOK via x-api-key header; consumer OAuth/session tokens NOT supported).
public sealed class AnthropicProvider : IAIProvider
{
    public const string DefaultBaseUrl = "https://api.anthropic.com/v1";
    public const string ApiVersion = "2023-06-01";

    private readonly HttpClient _http;
    private readonly Uri _baseUri;
    private readonly IApiKeyStore _keyStore;

    public AnthropicProvider(HttpClient httpClient, IApiKeyStore keyStore, string baseUrl = DefaultBaseUrl)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(keyStore);
        _http = httpClient;
        _keyStore = keyStore;
        _baseUri = HttpProviderHelpers.NormalizeBaseUri(baseUrl);
    }

    public string Id => "anthropic";
    public EnvironmentKind Environment => EnvironmentKind.Cloud;

    public async Task<ProviderHealth> CheckHealthAsync(CancellationToken cancellationToken)
    {
        var apiKey = _keyStore.GetKey(Id);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new ProviderHealth(false, "MISSING_API_KEY", "Configure ANTHROPIC_API_KEY.");
        }

        try
        {
            using var req = CreateRequest(HttpMethod.Get, "models", apiKey);
            using var res = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            return res.IsSuccessStatusCode
                ? new ProviderHealth(true, null)
                : new ProviderHealth(false, HttpProviderHelpers.MapStatusErrorCode(res.StatusCode));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new ProviderHealth(false, "TIMEOUT");
        }
        catch (HttpRequestException ex)
        {
            return new ProviderHealth(false, "UNREACHABLE", SecretRedactor.Redact(ex.Message, apiKey));
        }
    }

    public async Task<IReadOnlyList<Model>> GetModelsAsync(CancellationToken cancellationToken)
    {
        var apiKey = RequireKey();
        using var req = CreateRequest(HttpMethod.Get, "models", apiKey);
        using var res = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
        await HttpProviderHelpers.EnsureSuccessOrThrowAsync(res, Id, apiKey, cancellationToken).ConfigureAwait(false);

        await using var stream = await res.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var list = new List<Model>();
        foreach (var item in data.EnumerateArray())
        {
            if (item.TryGetProperty("id", out var idProp) && idProp.ValueKind == JsonValueKind.String)
            {
                var id = idProp.GetString();
                if (!string.IsNullOrWhiteSpace(id))
                {
                    list.Add(new Model(Id, id, Environment, Capability.Streaming, null, true));
                }
            }
        }

        return list;
    }

    public async Task<Response> GenerateAsync(Generation request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var apiKey = RequireKey();
        var payload = BuildPayload(request, stream: false);

        using var req = CreateRequest(HttpMethod.Post, "messages", apiKey);
        req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
        using var res = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
        await HttpProviderHelpers.EnsureSuccessOrThrowAsync(res, Id, apiKey, cancellationToken).ConfigureAwait(false);

        await using var stream = await res.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        var sb = new StringBuilder();
        if (doc.RootElement.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
        {
            foreach (var block in content.EnumerateArray())
            {
                if (block.TryGetProperty("type", out var typeProp) &&
                    typeProp.GetString() == "text" &&
                    block.TryGetProperty("text", out var textProp) &&
                    textProp.ValueKind == JsonValueKind.String)
                {
                    sb.Append(textProp.GetString());
                }
            }
        }

        var usage = doc.RootElement.TryGetProperty("usage", out var usageProp) && usageProp.ValueKind == JsonValueKind.Object
            ? new Usage(
                HttpProviderHelpers.TryGetInt64(usageProp, "input_tokens"),
                HttpProviderHelpers.TryGetInt64(usageProp, "output_tokens"),
                null,
                null)
            : new Usage(null, null, null, null);

        var model = doc.RootElement.TryGetProperty("model", out var mProp) && mProp.ValueKind == JsonValueKind.String
            ? mProp.GetString()
            : request.ModelId;

        return new Response(sb.ToString(), usage, model);
    }

    public async IAsyncEnumerable<Chunk> StreamAsync(
        Generation request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var apiKey = RequireKey();
        var payload = BuildPayload(request, stream: true);

        using var req = CreateRequest(HttpMethod.Post, "messages", apiKey);
        req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
        using var res = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        await HttpProviderHelpers.EnsureSuccessOrThrowAsync(res, Id, apiKey, cancellationToken).ConfigureAwait(false);

        long? inputTokens = null;
        await using var body = await res.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await foreach (var data in HttpProviderHelpers.ReadSseDataLinesAsync(body, cancellationToken).ConfigureAwait(false))
        {
            using var doc = JsonDocument.Parse(data);
            if (!doc.RootElement.TryGetProperty("type", out var typeProp))
            {
                continue;
            }

            var type = typeProp.GetString();
            if (type == "message_start" &&
                doc.RootElement.TryGetProperty("message", out var msg) &&
                msg.TryGetProperty("usage", out var startUsage))
            {
                inputTokens = HttpProviderHelpers.TryGetInt64(startUsage, "input_tokens");
            }
            else if (type == "content_block_delta" &&
                     doc.RootElement.TryGetProperty("delta", out var delta) &&
                     delta.TryGetProperty("text", out var textProp) &&
                     textProp.ValueKind == JsonValueKind.String)
            {
                var text = textProp.GetString() ?? string.Empty;
                if (text.Length > 0)
                {
                    yield return new Chunk(text);
                }
            }
            else if (type == "message_delta" &&
                     doc.RootElement.TryGetProperty("usage", out var endUsage))
            {
                var outputTokens = HttpProviderHelpers.TryGetInt64(endUsage, "output_tokens");
                yield return new Chunk(string.Empty, new Usage(inputTokens, outputTokens, null, null));
            }
        }
    }

    private string RequireKey()
    {
        var apiKey = _keyStore.GetKey(Id);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("[anthropic] MISSING_API_KEY: configure ANTHROPIC_API_KEY.");
        }

        return apiKey;
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativePath, string apiKey)
    {
        var req = new HttpRequestMessage(method, new Uri(_baseUri, relativePath));
        req.Headers.Add("x-api-key", apiKey);
        req.Headers.Add("anthropic-version", ApiVersion);
        return req;
    }

    private static string BuildPayload(Generation request, bool stream)
    {
        var body = new Dictionary<string, object?>
        {
            ["model"] = request.ModelId,
            ["max_tokens"] = request.MaxOutputTokens,
            ["stream"] = stream,
            ["messages"] = new[]
            {
                new { role = "user", content = request.Input }
            }
        };

        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
        {
            body["system"] = request.SystemPrompt;
        }

        if (request.Temperature is not null)
        {
            body["temperature"] = request.Temperature;
        }

        return JsonSerializer.Serialize(body);
    }
}
