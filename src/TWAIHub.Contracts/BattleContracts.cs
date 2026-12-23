using System.Text.Json.Serialization;

namespace TWAIHub.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<SessionPlayMode>))]
public enum SessionPlayMode
{
    Campaign,
    Battle
}

[JsonConverter(typeof(JsonStringEnumConverter<AiAlignmentRole>))]
public enum AiAlignmentRole
{
    Ally,
    Enemy
}

[JsonConverter(typeof(JsonStringEnumConverter<VoiceProviderKind>))]
public enum VoiceProviderKind
{
    None,
    WindowsNative,
    LocalAiModel,
    LocalVoicePack
}

public sealed record VoiceSettings(
    VoiceProviderKind Provider,
    string? VoiceNameOrModel,
    string? LocalVoicesDirectory,
    bool Enabled)
{
    public static VoiceSettings Default => new(VoiceProviderKind.None, null, null, false);
}

// Per-faction live assignment enabling dynamic switching in-game and multi-faction campaigns.
public sealed record FactionAiAssignment(
    GameId Game,
    string FactionId,
    AiAlignmentRole Role,
    string? LeaderPersonaId,
    string? StrategyId,
    string? ProviderId,
    string? ModelId);

public sealed record BattleEventEnvelope(
    string ProtocolVersion,
    string EventId,
    GameId Game,
    string EventType,
    string FactionId,
    string OpponentFactionId,
    string Summary,
    int ElapsedSeconds,
    bool IsMultiplayer);

public sealed record BattleProbeReport(
    string Version,
    string GameMode,
    bool IoOpen,
    bool HasEmpireBattle,
    bool HasBattleManager,
    bool HasScriptAiPlanner,
    bool HasConditions,
    bool HasEffect,
    bool CanLoadBattleHeader,
    string RawNotes);

public sealed record BattleDirectiveResult(
    string EventId,
    AiAlignmentRole Role,
    string FactionId,
    string DirectiveCode,
    string NarrativeText,
    bool ShouldSpeakAloud,
    bool LoggedToDebug,
    DateTimeOffset TimestampUtc);

// Integrated toggle flags for the 4 mod feature areas + Battle L1/L3 + Battle Level 2 VM (enforced in C# and Rome II Lua).
public sealed record ModFeaturesConfig(
    bool EnableSpatialPlanner = true,
    bool EnableExtenderBridge = true,
    bool EnableLivingDiplomacy = true,
    bool EnableSafeConsole = true,
    bool EnableBattleMode = true,
    bool EnableBattleLevel2 = true)
{
    public static ModFeaturesConfig AllEnabled => new();
}
