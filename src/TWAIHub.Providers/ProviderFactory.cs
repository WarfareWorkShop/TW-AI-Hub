using TWAIHub.Contracts;

namespace TWAIHub.Providers;

public static class ProviderFactory
{
    public const string OllamaDefaultUrl = "http://127.0.0.1:11434/v1";
    public const string LmStudioDefaultUrl = "http://127.0.0.1:1234/v1";
    public const string OpenAiDefaultUrl = "https://api.openai.com/v1";

    public static IReadOnlyDictionary<string, IAIProvider> CreateDefaults(
        HttpClient httpClient,
        IApiKeyStore? keyStore = null,
        string? ollamaBaseUrl = null,
        string? lmStudioBaseUrl = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        var keys = keyStore ?? CreateDefaultKeyStore();
        var ollamaUrl = NormalizeAndValidateUrl(string.IsNullOrWhiteSpace(ollamaBaseUrl) ? OllamaDefaultUrl : ollamaBaseUrl);
        var lmStudioUrl = NormalizeAndValidateUrl(string.IsNullOrWhiteSpace(lmStudioBaseUrl) ? LmStudioDefaultUrl : lmStudioBaseUrl);

        IAIProvider[] providers =
        [
            new OpenAiCompatibleProvider("ollama", EnvironmentKind.Local, ollamaUrl, httpClient),
            new OpenAiCompatibleProvider("lmstudio", EnvironmentKind.Local, lmStudioUrl, httpClient),
            new OpenAiCompatibleProvider("openai", EnvironmentKind.Cloud, OpenAiDefaultUrl, httpClient, keys, requireApiKey: true),
            new GeminiProvider(httpClient, keys),
            new AnthropicProvider(httpClient, keys)
        ];

        return providers.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
    }

    public static string NormalizeAndValidateUrl(string rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            throw new ArgumentException("Server URL cannot be empty.", nameof(rawUrl));
        }

        var trimmed = rawUrl.Trim().TrimEnd('/');
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException($"Invalid server URL (expected http:// or https://): {rawUrl}", nameof(rawUrl));
        }

        return trimmed;
    }

    public static IApiKeyStore CreateDefaultKeyStore() =>
        WindowsCredentialStore.IsSupported
            ? new CompositeApiKeyStore(new WindowsCredentialStore(), new EnvironmentApiKeyStore())
            : new EnvironmentApiKeyStore();
}
