using System.Text.RegularExpressions;

namespace TWAIHub.Core;

public static partial class SecretRedactor
{
    [GeneratedRegex(@"(sk-[A-Za-z0-9_\-]{12,}|AIza[0-9A-Za-z\-_]{20,}|sk-ant-[A-Za-z0-9_\-]{12,}|Bearer\s+[A-Za-z0-9\._\-]{12,})", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();

    public static string Redact(string? input, params string?[] knownSecrets)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        var result = input;
        foreach (var secret in knownSecrets)
        {
            if (!string.IsNullOrEmpty(secret))
            {
                result = result.Replace(secret, "[REDACTED]", StringComparison.Ordinal);
            }
        }

        return TokenPattern().Replace(result, "[REDACTED]");
    }
}
