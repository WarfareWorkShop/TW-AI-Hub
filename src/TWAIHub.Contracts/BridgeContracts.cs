using System.Text.Json.Serialization;

namespace TWAIHub.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<GameId>))]
public enum GameId
{
    Warhammer3,
    Rome2,
    Shogun2,
    Attila,
    ThreeKingdoms,
    TroyPharaoh
}

[JsonConverter(typeof(JsonStringEnumConverter<BridgeRequestKind>))]
public enum BridgeRequestKind
{
    Diplomacy,
    CampaignBriefing,
    EventDialogue,
    Advisor
}

[JsonConverter(typeof(JsonStringEnumConverter<BridgeStatus>))]
public enum BridgeStatus
{
    Ok,
    Rejected,
    Error
}

public static class BridgeProtocol
{
    public const string CurrentVersion = "1.0";
    public const int MaxMessageBytes = 262_144;
    public const string NoAction = "none";
}

public sealed record BridgeRequest(
    string ProtocolVersion,
    string MessageId,
    GameId Game,
    string CampaignId,
    int Turn,
    bool IsMultiplayer,
    BridgeRequestKind Kind,
    string PlayerFaction,
    string TargetFaction,
    string PlayerMessage,
    string? ContextSummary = null,
    string? SpatialSummary = null,
    IReadOnlyList<string>? AllowedActions = null,
    int MaxOutputTokens = 400,
    ContentLanguage Language = ContentLanguage.Es);

public sealed record BridgeResponse(
    string ProtocolVersion,
    string InReplyTo,
    GameId Game,
    BridgeStatus Status,
    string? ErrorCode,
    string ReplyText,
    string ProposedAction,
    string ProposedActionArgumentsJson,
    string? ProposedActionDigest,
    string? ProviderId,
    string? ModelId,
    long? InputTokens,
    long? OutputTokens);

public sealed record GameCapabilities(
    GameId Game,
    string DisplayName,
    string EngineProfile,
    bool SupportsCampaignEvents,
    bool SupportsDiplomacyReply,
    bool SupportsInGameActionProposals,
    bool SupportsSpatialSummary,
    IReadOnlySet<string> SupportedActions,
    string IntegrationNotes);

public interface IGameAdapter
{
    GameId Game { get; }
    GameCapabilities Capabilities { get; }
    string BuildSystemPrompt(BridgeRequest request, IReadOnlyList<string> recentMemories, string? factionPersona);
    bool IsActionAllowed(BridgeRequest request, string action);
    BridgeResponse ValidateAndFormat(BridgeRequest request, BridgeResponse response);
}

public sealed record FactionMemoryEntry(
    string CampaignId,
    GameId Game,
    string FactionId,
    int Turn,
    string Summary,
    DateTimeOffset RecordedUtc);

public sealed record StructuredAiReply(
    string Reply,
    string Action,
    string ArgumentsJson);
