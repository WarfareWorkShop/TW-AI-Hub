using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using TWAIHub.Contracts;
using TWAIHub.Core;

namespace TWAIHub.Providers;

// Native Google Gemini API (BYOK via x-goog-api-key header, never in query string).
public sealed class GeminiProvider : IAIProvider
{
    public const string DefaultBaseUrl = "https://generativelanguage.googleapis.com/v1beta";

    private readonly HttpClient _http;
    private readonly Uri _baseUri;
    private readonly IApiKeyStore _keyStore;

    public GeminiProvider(HttpClient httpClient, IApiKeyStore keyStore, string baseUrl = DefaultBaseUrl)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(keyStore);
        _http = httpClient;
        _keyStore = keyStore;
        _baseUri = HttpProviderHelpers.NormalizeBaseUri(baseUrl);
    }

    public string Id => "gemini";
    public EnvironmentKind Environment => EnvironmentKind.Cloud;

    public async Task<ProviderHealth> CheckHealthAsync(CancellationToken cancellationToken)
    {
        var apiKey = _keyStore.GetKey(Id);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new ProviderHealth(false, "MISSING_API_KEY", "Configure GEMINI_API_KEY.");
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

        if (!doc.RootElement.TryGetProperty("models", out var modelsArr) || modelsArr.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var list = new List<Model>();
        foreach (var item in modelsArr.EnumerateArray())
        {
            if (item.TryGetProperty("name", out var nameProp) && nameProp.ValueKind == JsonValueKind.String)
            {
                var raw = nameProp.GetString() ?? string.Empty;
                var id = raw.StartsWith("models/", StringComparison.Ordinal) ? raw[7..] : raw;
                if (!string.IsNullOrWhiteSpace(id))
                {
                    var context = item.TryGetProperty("inputTokenLimit", out var lim) && lim.TryGetInt32(out var ctx) ? ctx : (int?)null;
                    list.Add(new Model(Id, id, Environment, Capability.Streaming, context, true));
                }
            }
        }

        return list;
    }

    public async Task<Response> GenerateAsync(Generation request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var apiKey = RequireKey();
        var payload = BuildPayload(request);

        using var req = CreateRequest(HttpMethod.Post, $"models/{Uri.EscapeDataString(request.ModelId)}:generateContent", apiKey);
        req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
        using var res = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
        await HttpProviderHelpers.EnsureSuccessOrThrowAsync(res, Id, apiKey, cancellationToken).ConfigureAwait(false);

        await using var stream = await res.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        var text = ExtractText(doc.RootElement);
        var usage = ParseUsage(doc.RootElement);
        return new Response(text, usage, request.ModelId);
    }

    public async IAsyncEnumerable<Chunk> StreamAsync(
        Generation request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var apiKey = RequireKey();
        var payload = BuildPayload(request);

        using var req = CreateRequest(HttpMethod.Post, $"models/{Uri.EscapeDataString(request.ModelId)}:streamGenerateContent?alt=sse", apiKey);
        req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
        using var res = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        await HttpProviderHelpers.EnsureSuccessOrThrowAsync(res, Id, apiKey, cancellationToken).ConfigureAwait(false);

        await using var body = await res.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await foreach (var data in HttpProviderHelpers.ReadSseDataLinesAsync(body, cancellationToken).ConfigureAwait(false))
        {
            using var doc = JsonDocument.Parse(data);
            var text = ExtractText(doc.RootElement);
            var usage = doc.RootElement.TryGetProperty("usageMetadata", out _) ? ParseUsage(doc.RootElement) : null;
            if (text.Length > 0 || usage is not null)
            {
                yield return new Chunk(text, usage);
            }
        }
    }

    private string RequireKey()
    {
        var apiKey = _keyStore.GetKey(Id);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("[gemini] MISSING_API_KEY: configure GEMINI_API_KEY.");
        }

        return apiKey;
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativePath, string apiKey)
    {
        var req = new HttpRequestMessage(method, new Uri(_baseUri, relativePath));
        req.Headers.Add("x-goog-api-key", apiKey);
        return req;
    }

    private static string BuildPayload(Generation request)
    {
        var genConfig = new Dictionary<string, object?>
        {
            ["maxOutputTokens"] = request.MaxOutputTokens
        };
        if (request.Temperature is not null)
        {
            genConfig["temperature"] = request.Temperature;
        }

        var body = new Dictionary<string, object?>
        {
            ["contents"] = new[]
            {
                new { role = "user", parts = new[] { new { text = request.Input } } }
            },
            ["generationConfig"] = genConfig
        };

        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
        {
            body["systemInstruction"] = new
            {
                parts = new[] { new { text = request.SystemPrompt } }
            };
        }

        return JsonSerializer.Serialize(body);
    }

    private static string ExtractText(JsonElement root)
    {
        if (!root.TryGetProperty("candidates", out var candidates) ||
            candidates.ValueKind != JsonValueKind.Array ||
            candidates.GetArrayLength() == 0)
        {
            return string.Empty;
        }

        var cand = candidates[0];
        if (!cand.TryGetProperty("content", out var content) ||
            !content.TryGetProperty("parts", out var parts) ||
            parts.ValueKind != JsonValueKind.Array)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var part in parts.EnumerateArray())
        {
            if (part.TryGetProperty("text", out var textProp) && textProp.ValueKind == JsonValueKind.String)
            {
                sb.Append(textProp.GetString());
            }
        }

        return sb.ToString();
    }

    private static Usage ParseUsage(JsonElement root)
    {
        if (root.TryGetProperty("usageMetadata", out var meta) && meta.ValueKind == JsonValueKind.Object)
        {
            return new Usage(
                HttpProviderHelpers.TryGetInt64(meta, "promptTokenCount"),
                HttpProviderHelpers.TryGetInt64(meta, "candidatesTokenCount"),
                null,
                null);
        }

        return new Usage(null, null, null, null);
    }
}
