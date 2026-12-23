using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using TWAIHub.Contracts;
using TWAIHub.Core;

namespace TWAIHub.Providers;

// Covers Ollama (/v1), LM Studio (/v1), OpenAI Platform (/v1), and other verified OpenAI-compatible endpoints.
// BYOK / local only — never accepts consumer subscription cookies or OAuth tokens.
public sealed class OpenAiCompatibleProvider : IAIProvider
{
    private readonly HttpClient _http;
    private readonly Uri _baseUri;
    private readonly IApiKeyStore? _keyStore;
    private readonly bool _requireApiKey;

    public OpenAiCompatibleProvider(
        string id,
        EnvironmentKind environment,
        string baseUrl,
        HttpClient httpClient,
        IApiKeyStore? keyStore = null,
        bool requireApiKey = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(httpClient);
        Id = id;
        Environment = environment;
        _baseUri = HttpProviderHelpers.NormalizeBaseUri(baseUrl);
        _http = httpClient;
        _keyStore = keyStore;
        _requireApiKey = requireApiKey;
    }

    public string Id { get; }
    public EnvironmentKind Environment { get; }

    public async Task<ProviderHealth> CheckHealthAsync(CancellationToken cancellationToken)
    {
        var apiKey = _keyStore?.GetKey(Id);
        if (_requireApiKey && string.IsNullOrWhiteSpace(apiKey))
        {
            return new ProviderHealth(false, "MISSING_API_KEY", $"Falta API key para {Id}.");
        }

        try
        {
            using var req = CreateRequest(HttpMethod.Get, "models", apiKey);
            using var res = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode)
            {
                return new ProviderHealth(false, HttpProviderHelpers.MapStatusErrorCode(res.StatusCode));
            }

            return new ProviderHealth(true, null);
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
        var apiKey = RequireKeyIfNeeded();
        using var req = CreateRequest(HttpMethod.Get, "models", apiKey);
        using var res = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
        await HttpProviderHelpers.EnsureSuccessOrThrowAsync(res, Id, apiKey, cancellationToken).ConfigureAwait(false);

        await using var stream = await res.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var models = new List<Model>();
        foreach (var item in data.EnumerateArray())
        {
            if (item.TryGetProperty("id", out var idProp) && idProp.ValueKind == JsonValueKind.String)
            {
                var modelId = idProp.GetString();
                if (!string.IsNullOrWhiteSpace(modelId))
                {
                    models.Add(new Model(Id, modelId, Environment, Capability.Streaming, null, true));
                }
            }
        }

        return models;
    }

    public async Task<Response> GenerateAsync(Generation request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var apiKey = RequireKeyIfNeeded();
        var payload = BuildChatPayload(request, stream: false);

        // Local LM Studio / LM Link can transiently return 400 ("No models loaded" / "Channel Error")
        // or 502/503 for a few seconds during a peer_keepalive_timeout reconnect. Retry gently.
        var maxAttempts = Environment == EnvironmentKind.Local ? 3 : 1;
        HttpResponseMessage? res = null;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            using var req = CreateRequest(HttpMethod.Post, "chat/completions", apiKey);
            req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
            res = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
            if (res.IsSuccessStatusCode || attempt == maxAttempts)
            {
                break;
            }

            var transient = (int)res.StatusCode is 502 or 503 or 504;
            if (!transient && (int)res.StatusCode == 400)
            {
                var errPreview = await res.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                transient = errPreview.Contains("No models loaded", StringComparison.OrdinalIgnoreCase) ||
                            errPreview.Contains("Channel Error", StringComparison.OrdinalIgnoreCase);
            }

            if (!transient)
            {
                break;
            }

            res.Dispose();
            await Task.Delay(TimeSpan.FromSeconds(attempt * 3), cancellationToken).ConfigureAwait(false);
        }

        using var finalRes = res!;
        await HttpProviderHelpers.EnsureSuccessOrThrowAsync(finalRes, Id, apiKey, cancellationToken).ConfigureAwait(false);

        await using var stream = await finalRes.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        var text = string.Empty;
        if (doc.RootElement.TryGetProperty("choices", out var choices) &&
            choices.ValueKind == JsonValueKind.Array &&
            choices.GetArrayLength() > 0 &&
            choices[0].TryGetProperty("message", out var message))
        {
            if (message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String)
            {
                text = content.GetString() ?? string.Empty;
            }

            // Thinking models (e.g. Qwen4 / Qwen3.5 / DeepSeek-R1) may spend tokens in reasoning_content.
            if (string.IsNullOrWhiteSpace(text) &&
                message.TryGetProperty("reasoning_content", out var reasoning) &&
                reasoning.ValueKind == JsonValueKind.String)
            {
                text = reasoning.GetString() ?? string.Empty;
            }
        }

        var usage = ParseUsage(doc.RootElement);
        var model = doc.RootElement.TryGetProperty("model", out var mProp) && mProp.ValueKind == JsonValueKind.String
            ? mProp.GetString()
            : request.ModelId;

        return new Response(text, usage, model);
    }

    public async IAsyncEnumerable<Chunk> StreamAsync(
        Generation request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var apiKey = RequireKeyIfNeeded();
        var payload = BuildChatPayload(request, stream: true);

        using var req = CreateRequest(HttpMethod.Post, "chat/completions", apiKey);
        req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
        using var res = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        await HttpProviderHelpers.EnsureSuccessOrThrowAsync(res, Id, apiKey, cancellationToken).ConfigureAwait(false);

        await using var body = await res.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await foreach (var data in HttpProviderHelpers.ReadSseDataLinesAsync(body, cancellationToken).ConfigureAwait(false))
        {
            if (string.Equals(data, "[DONE]", StringComparison.Ordinal))
            {
                yield break;
            }

            Chunk? chunk = null;
            try
            {
                using var doc = JsonDocument.Parse(data);
                var deltaText = string.Empty;
                if (doc.RootElement.TryGetProperty("choices", out var choices) &&
                    choices.ValueKind == JsonValueKind.Array &&
                    choices.GetArrayLength() > 0 &&
                    choices[0].TryGetProperty("delta", out var delta) &&
                    delta.TryGetProperty("content", out var content) &&
                    content.ValueKind == JsonValueKind.String)
                {
                    deltaText = content.GetString() ?? string.Empty;
                }

                var finalUsage = doc.RootElement.TryGetProperty("usage", out var usageProp) && usageProp.ValueKind == JsonValueKind.Object
                    ? ParseUsageObject(usageProp)
                    : null;

                if (deltaText.Length > 0 || finalUsage is not null)
                {
                    chunk = new Chunk(deltaText, finalUsage);
                }
            }
            catch (JsonException)
            {
                throw new InvalidDataException($"[{Id}] Fragmento SSE JSON inválido.");
            }

            if (chunk is not null)
            {
                yield return chunk;
            }
        }
    }

    private string? RequireKeyIfNeeded()
    {
        var apiKey = _keyStore?.GetKey(Id);
        if (_requireApiKey && string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException($"[{Id}] MISSING_API_KEY: configure la variable de entorno o almacén seguro.");
        }

        return apiKey;
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativePath, string? apiKey)
    {
        var req = new HttpRequestMessage(method, new Uri(_baseUri, relativePath));
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }

        return req;
    }

    private static string BuildChatPayload(Generation request, bool stream)
    {
        var messages = new List<object>();
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
        {
            messages.Add(new { role = "system", content = request.SystemPrompt });
        }

        messages.Add(new { role = "user", content = request.Input });

        var body = new Dictionary<string, object?>
        {
            ["model"] = request.ModelId,
            ["messages"] = messages,
            ["max_tokens"] = request.MaxOutputTokens,
            ["stream"] = stream
        };

        if (request.Temperature is not null)
        {
            body["temperature"] = request.Temperature;
        }

        return JsonSerializer.Serialize(body);
    }

    private static Usage ParseUsage(JsonElement root)
    {
        if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
        {
            return ParseUsageObject(usage);
        }

        return new Usage(null, null, null, null);
    }

    private static Usage ParseUsageObject(JsonElement usage) =>
        new(
            HttpProviderHelpers.TryGetInt64(usage, "prompt_tokens"),
            HttpProviderHelpers.TryGetInt64(usage, "completion_tokens"),
            null,
            null);
}
