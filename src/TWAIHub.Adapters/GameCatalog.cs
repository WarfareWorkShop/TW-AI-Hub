using TWAIHub.Contracts;
using TWAIHub.Core;

namespace TWAIHub.Adapters;

public sealed record GameFactionOption(
    string Id,
    string DisplayNameEs,
    string DisplayNameEn,
    string? CampaignId = null,
    string? DefaultPersonaId = null,
    string? DefaultStrategyId = null)
{
    public string GetDisplayName(ContentLanguage language) =>
        language == ContentLanguage.En ? DisplayNameEn : DisplayNameEs;
}

// Per-game and per-DLC curated catalog so the launcher only shows components valid for the selected game/campaign.
public static class GameCatalog
{
    public static IReadOnlyList<GameCampaignOption> GetCampaigns(GameId game) =>
        GameCampaignCatalog.CampaignsByGame.TryGetValue(game, out var list) ? list : [];

    public static GameCampaignOption? GetDefaultCampaign(GameId game)
    {
        var list = GetCampaigns(game);
        return list.Count > 0 ? list[0] : null;
    }

    public static IReadOnlyList<GameFactionOption> GetFactions(GameId game)
    {
        var campaigns = GetCampaigns(game);
        if (campaigns.Count == 0)
        {
            return [];
        }

        return GetFactions(game, campaigns[0].Id);
    }

    public static IReadOnlyList<GameFactionOption> GetFactions(GameId game, string? campaignId)
    {
        if (string.IsNullOrWhiteSpace(campaignId))
        {
            return GetFactions(game);
        }

        var validCampaign = GetCampaigns(game).Any(c => string.Equals(c.Id, campaignId, StringComparison.OrdinalIgnoreCase));
        if (!validCampaign)
        {
            return [];
        }

        return GameCampaignCatalog.FactionsByCampaign.TryGetValue(campaignId, out var list) ? list : [];
    }

    public static GameFactionOption? GetDefaultFaction(GameId game, string? campaignId = null)
    {
        var list = GetFactions(game, campaignId);
        return list.Count > 0 ? list[0] : null;
    }

    // Returns only general strategic archetypes (Game == null, Kind == StrategyArchetype).
    public static IReadOnlyList<FactionPersona> GetGeneralStrategies(FactionPersonaRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        return registry.GetGeneralStrategies();
    }

    // Returns historical/canon leaders valid for the selected game and optional campaign/DLC (plus game-wide leaders with CampaignId == null).
    public static IReadOnlyList<FactionPersona> GetLeadersForCampaign(
        FactionPersonaRegistry registry,
        GameId game,
        string? campaignId)
    {
        ArgumentNullException.ThrowIfNull(registry);
        return registry.All
            .Where(p => p.Game == game &&
                        p.Kind == FactionPersonaKind.HistoricalLeader &&
                        (p.CampaignId is null || string.IsNullOrWhiteSpace(campaignId) ||
                         string.Equals(p.CampaignId, campaignId, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(p => p.DisplayNameEs, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // Returns only personas specific to the selected game plus generic archetypes (Game == null).
    public static IReadOnlyList<FactionPersona> GetPersonasForGame(FactionPersonaRegistry registry, GameId game)
    {
        ArgumentNullException.ThrowIfNull(registry);
        return registry.All
            .Where(p => p.Game is null || p.Game == game)
            .OrderBy(p => p.Game is null ? 1 : 0)
            .ThenBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string GetCapabilitiesSummary(GameId game, ContentLanguage language)
    {
        var adapter = DefaultAdapters.All.First(a => a.Game == game);
        var caps = adapter.Capabilities;
        var actions = string.Join(", ", caps.SupportedActions.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));

        if (language == ContentLanguage.En)
        {
            var mode = caps.SupportsInGameActionProposals ? "Diplomacy + action proposals" : "Advisor / narrative only";
            return $"{caps.DisplayName} | {caps.EngineProfile} | Mode: {mode} | Actions: {actions}";
        }

        var modeEs = caps.SupportsInGameActionProposals ? "Diplomacia + propuestas de acción" : "Solo consejero / narrativo";
        return $"{caps.DisplayName} | {caps.EngineProfile} | Modo: {modeEs} | Acciones: {actions}";
    }
}
