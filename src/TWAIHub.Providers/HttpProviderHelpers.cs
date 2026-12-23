using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using TWAIHub.Core;

namespace TWAIHub.Providers;

internal static class HttpProviderHelpers
{
    public static Uri NormalizeBaseUri(string baseUrl)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);
        var trimmed = baseUrl.TrimEnd('/') + "/";
        return new Uri(trimmed, UriKind.Absolute);
    }

    public static string MapStatusErrorCode(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "UNAUTHORIZED",
        HttpStatusCode.TooManyRequests => "RATE_LIMITED",
        HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => "TIMEOUT",
        HttpStatusCode.NotFound => "NOT_FOUND",
        _ => $"HTTP_{(int)statusCode}"
    };

    public static async Task EnsureSuccessOrThrowAsync(
        HttpResponseMessage response,
        string providerId,
        string? secret,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var code = MapStatusErrorCode(response.StatusCode);
        var body = string.Empty;
        try
        {
            body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (body.Length > 300)
            {
                body = body[..300];
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Ignore unreadable error bodies.
        }

        var safeBody = SecretRedactor.Redact(body, secret);
        throw new ProviderHttpException(providerId, code, response.StatusCode, safeBody);
    }

    public static async IAsyncEnumerable<string> ReadSseDataLinesAsync(
        Stream stream,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream);
        while (!cancellationToken.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                yield break;
            }

            if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                var data = line[5..].TrimStart();
                if (data.Length > 0)
                {
                    yield return data;
                }
            }
        }
    }

    public static long? TryGetInt64(JsonElement obj, string propertyName) =>
        obj.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.Number && prop.TryGetInt64(out var val)
            ? val
            : null;
}

public sealed class ProviderHttpException(
    string providerId,
    string errorCode,
    HttpStatusCode statusCode,
    string safeMessage)
    : HttpRequestException($"[{providerId}] {errorCode}: {safeMessage}", null, statusCode)
{
    public string ProviderId { get; } = providerId;
    public string ErrorCode { get; } = errorCode;
}
