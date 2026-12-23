namespace TWAIHub.Contracts;

public interface ICampaignMemoryStore
{
    void Record(FactionMemoryEntry entry);
    IReadOnlyList<FactionMemoryEntry> GetRecent(GameId game, string campaignId, string factionId, int limit = 8);
}

public sealed record AuditEntry(
    string Id,
    DateTimeOffset TimestampUtc,
    GameId Game,
    string CampaignId,
    string FactionId,
    string EventType,
    string Status,
    string? ErrorCode,
    string? ProviderId,
    string? ModelId,
    long? InputTokens,
    long? OutputTokens,
    string Summary);

public sealed record TokenBudgetPolicy(
    long MaxTotalTokensPerCampaign,
    int MaxOutputTokensPerTurn);

public sealed record TokenUsageSummary(
    long KnownInputTokens,
    long KnownOutputTokens,
    int CallsWithUnknownUsage,
    int TotalCalls)
{
    public long TotalKnownTokens => KnownInputTokens + KnownOutputTokens;
}

public enum FactionPersonaKind
{
    StrategyArchetype = 0,
    HistoricalLeader = 1
}

public sealed record FactionPersona(
    string Id,
    GameId? Game,
    string DisplayNameEs,
    string DisplayNameEn,
    string PromptEs,
    string PromptEn,
    FactionPersonaKind Kind = FactionPersonaKind.StrategyArchetype,
    string? CampaignId = null,
    string? FactionId = null,
    string? LeaderNameEs = null,
    string? LeaderNameEn = null,
    string? DefaultStrategyId = null,
    string? TraitNameEs = null,
    string? TraitNameEn = null,
    string? TraitPromptEs = null,
    string? TraitPromptEn = null,
    string? SourceBasisEs = null,
    string? SourceBasisEn = null,
    string? VoiceStyleEs = null,
    string? VoiceStyleEn = null,
    string? RedLinesEs = null,
    string? RedLinesEn = null);

public sealed record DetectedGame(
    GameId Game,
    string DisplayName,
    string InstallPath,
    string DetectionSource,
    bool ExecutableExists);

public sealed record GameProfile(
    GameId Game,
    string DisplayName,
    string? InstallPath,
    string? MailboxPath,
    string? ScriptLogPath,
    string PreferredProviderId,
    string? PreferredModelId,
    bool AllowCloudTransmission,
    ContentLanguage Language,
    long CampaignTokenBudget);
