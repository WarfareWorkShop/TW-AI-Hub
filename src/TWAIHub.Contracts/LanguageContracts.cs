using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;

namespace TWAIHub.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<ContentLanguage>))]
public enum ContentLanguage
{
    Es,
    En
}

public static class LanguageHelper
{
    public static ContentLanguage ParseOrDefault(string? value, ContentLanguage fallback = ContentLanguage.Es)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        var normalized = value.Trim().ToLowerInvariant();
        if (normalized.StartsWith("en", StringComparison.Ordinal))
        {
            return ContentLanguage.En;
        }

        if (normalized.StartsWith("es", StringComparison.Ordinal))
        {
            return ContentLanguage.Es;
        }

        return fallback;
    }

    public static string ToCode(this ContentLanguage language) =>
        language == ContentLanguage.En ? "en" : "es";
}
