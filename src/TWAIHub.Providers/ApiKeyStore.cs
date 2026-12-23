namespace TWAIHub.Providers;

public interface IApiKeyStore
{
    string? GetKey(string providerId);
}

public sealed class EnvironmentApiKeyStore : IApiKeyStore
{
    private static readonly Dictionary<string, string> EnvVars = new(StringComparer.OrdinalIgnoreCase)
    {
        ["openai"] = "OPENAI_API_KEY",
        ["gemini"] = "GEMINI_API_KEY",
        ["anthropic"] = "ANTHROPIC_API_KEY"
    };

    public string? GetKey(string providerId)
    {
        if (string.IsNullOrWhiteSpace(providerId))
        {
            return null;
        }

        if (EnvVars.TryGetValue(providerId, out var name))
        {
            var value = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        var fallback = Environment.GetEnvironmentVariable($"TWAIHUB_{providerId.ToUpperInvariant()}_API_KEY");
        return string.IsNullOrWhiteSpace(fallback) ? null : fallback.Trim();
    }
}

public sealed class InMemoryApiKeyStore : IApiKeyStore
{
    private readonly Dictionary<string, string> _keys = new(StringComparer.OrdinalIgnoreCase);

    public void SetKey(string providerId, string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        _keys[providerId] = apiKey.Trim();
    }

    public string? GetKey(string providerId) =>
        _keys.TryGetValue(providerId, out var value) ? value : null;
}
