using System.IO;
using System.Text.Json;
using TWAIHub.Contracts;
using TWAIHub.Providers;

namespace TWAIHub.Studio;

public sealed record StudioSettings(
    string OllamaBaseUrl,
    string LmStudioBaseUrl,
    GameId SelectedGame,
    string SelectedProviderId,
    string? SelectedModelId,
    ContentLanguage Language,
    string? SelectedCampaignId = null,
    string? SelectedFactionId = null,
    string? SelectedPersonaId = null,
    string? SelectedStrategyId = null,
    SessionPlayMode PlayMode = SessionPlayMode.Campaign,
    AiAlignmentRole AiRole = AiAlignmentRole.Ally,
    VoiceProviderKind VoiceProvider = VoiceProviderKind.None,
    string? VoiceSelection = null,
    bool EnableSpatialPlanner = true,
    bool EnableExtenderBridge = true,
    bool EnableLivingDiplomacy = true,
    bool EnableSafeConsole = true,
    bool EnableBattleMode = true,
    bool EnableBattleLevel2 = true)
{
    public ModFeaturesConfig ToModFeaturesConfig() => new(
        EnableSpatialPlanner,
        EnableExtenderBridge,
        EnableLivingDiplomacy,
        EnableSafeConsole,
        EnableBattleMode,
        EnableBattleLevel2);

    public static StudioSettings Default => new(
        ProviderFactory.OllamaDefaultUrl,
        ProviderFactory.LmStudioDefaultUrl,
        GameId.Rome2,
        "lmstudio",
        null,
        ContentLanguage.Es);
}

public static class StudioSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static StudioSettings Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return StudioSettings.Default;
        }

        try
        {
            var json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize<StudioSettings>(json, JsonOptions);
            return loaded ?? StudioSettings.Default;
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return StudioSettings.Default;
        }
    }

    public static void Save(string path, StudioSettings settings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(settings);

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(tmp, json);
        File.Move(tmp, path, overwrite: true);
    }
}
