using System.Text.Json.Serialization;

namespace TWAIHub.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<PromiseKind>))]
public enum PromiseKind
{
    Peace,
    Trade,
    NonAggression,
    Alliance,
    Tribute,
    MutualDefense,
    SupportWar
}

[JsonConverter(typeof(JsonStringEnumConverter<PromiseStatus>))]
public enum PromiseStatus
{
    Active,
    Fulfilled,
    Broken,
    Expired
}

public sealed record DiplomaticPromise(
    string Id,
    GameId Game,
    string CampaignId,
    string FromFaction,
    string ToFaction,
    PromiseKind Kind,
    int PromisedTurn,
    int ExpiresTurn,
    PromiseStatus Status,
    string Summary,
    DateTimeOffset UpdatedUtc);

[JsonConverter(typeof(JsonStringEnumConverter<InboxMessageKind>))]
public enum InboxMessageKind
{
    Letter,
    CourtBriefing,
    Rumor,
    Warning
}

[JsonConverter(typeof(JsonStringEnumConverter<InboxStatus>))]
public enum InboxStatus
{
    Unread,
    Read,
    Archived
}

public sealed record FactionInboxMessage(
    string Id,
    GameId Game,
    string CampaignId,
    string SenderFaction,
    string RecipientFaction,
    int Turn,
    InboxMessageKind Kind,
    string Subject,
    string Body,
    InboxStatus Status,
    DateTimeOffset CreatedUtc);

public sealed record StrategicPlan(
    string CampaignId,
    GameId Game,
    string FactionId,
    string Stance,
    string Objective,
    IReadOnlyList<string> Milestones,
    int CreatedTurn,
    int NextReviewTurn,
    bool NeedsReplan,
    string? ReplanReason,
    DateTimeOffset UpdatedUtc);

public sealed record SpatialNode(
    string Id,
    string Label,
    int X,
    int Y,
    string OwnerFaction,
    string Kind, // "settlement", "army", "capital", "port"
    bool Visible);

public sealed record SpatialSnapshot(
    GameId Game,
    string CampaignId,
    string ViewerFaction,
    int Width,
    int Height,
    IReadOnlyList<SpatialNode> Nodes);

public sealed record ConsoleCommandResult(
    bool Success,
    string Command,
    string Output,
    string? QueuedActionLine = null);
