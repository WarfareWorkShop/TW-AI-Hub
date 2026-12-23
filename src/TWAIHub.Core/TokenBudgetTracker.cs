using TWAIHub.Contracts;

namespace TWAIHub.Core;

public sealed class TokenBudgetTracker
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, (long Input, long Output, int Unknown, int Calls)> _usage = new(StringComparer.Ordinal);

    public TokenBudgetTracker(TokenBudgetPolicy? defaultPolicy = null)
    {
        DefaultPolicy = defaultPolicy ?? new TokenBudgetPolicy(MaxTotalTokensPerCampaign: 100_000, MaxOutputTokensPerTurn: 600);
    }

    public TokenBudgetPolicy DefaultPolicy { get; }

    public bool CanExecute(GameId game, string campaignId, int requestedOutputTokens, TokenBudgetPolicy? policy = null)
    {
        var effective = policy ?? DefaultPolicy;
        if (requestedOutputTokens <= 0 || requestedOutputTokens > effective.MaxOutputTokensPerTurn)
        {
            return false;
        }

        var summary = GetSummary(game, campaignId);
        return summary.TotalKnownTokens + requestedOutputTokens <= effective.MaxTotalTokensPerCampaign;
    }

    public void Record(GameId game, string campaignId, long? inputTokens, long? outputTokens)
    {
        var key = Key(game, campaignId);
        lock (_gate)
        {
            _usage.TryGetValue(key, out var cur);
            var addIn = inputTokens ?? 0;
            var addOut = outputTokens ?? 0;
            var addUnknown = inputTokens is null || outputTokens is null ? 1 : 0;
            _usage[key] = (cur.Input + addIn, cur.Output + addOut, cur.Unknown + addUnknown, cur.Calls + 1);
        }
    }

    public TokenUsageSummary GetSummary(GameId game, string campaignId)
    {
        var key = Key(game, campaignId);
        lock (_gate)
        {
            return _usage.TryGetValue(key, out var cur)
                ? new TokenUsageSummary(cur.Input, cur.Output, cur.Unknown, cur.Calls)
                : new TokenUsageSummary(0, 0, 0, 0);
        }
    }

    private static string Key(GameId game, string campaignId) => $"{game}::{campaignId}";
}
