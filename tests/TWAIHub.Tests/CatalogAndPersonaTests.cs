using TWAIHub.Adapters;
using TWAIHub.Contracts;
using TWAIHub.Core;
using Xunit;

namespace TWAIHub.Tests;

public sealed class CatalogAndPersonaTests
{
    [Fact]
    public void EveryGameHasCampaignsDlcsAndValidFactionLeaderStrategyMappings()
    {
        var registry = new FactionPersonaRegistry();
        var strategies = GameCatalog.GetGeneralStrategies(registry);
        Assert.Equal(4, strategies.Count);

        var strategyIds = strategies.Select(s => s.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("pragmatic_diplomat", strategyIds);
        Assert.Contains("proud_expansionist", strategyIds);
        Assert.Contains("cautious_guardian", strategyIds);
        Assert.Contains("mercantile_hegemon", strategyIds);

        foreach (var game in Enum.GetValues<GameId>())
        {
            var campaigns = GameCatalog.GetCampaigns(game);
            Assert.NotEmpty(campaigns);
            Assert.Contains(campaigns, c => c.IsDlc);
            Assert.Equal(campaigns.Count, campaigns.Select(c => c.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());

            foreach (var campaign in campaigns)
            {
                var factions = GameCatalog.GetFactions(game, campaign.Id);
                Assert.NotEmpty(factions);
                Assert.Equal(factions.Count, factions.Select(f => f.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());

                foreach (var faction in factions)
                {
                    Assert.Equal(campaign.Id, faction.CampaignId);
                    Assert.False(string.IsNullOrWhiteSpace(faction.DisplayNameEs));
                    Assert.False(string.IsNullOrWhiteSpace(faction.DisplayNameEn));

                    if (!string.IsNullOrWhiteSpace(faction.DefaultPersonaId))
                    {
                        var leader = registry.Get(faction.DefaultPersonaId);
                        Assert.NotNull(leader);
                        Assert.Equal(game, leader!.Game);
                    }

                    if (!string.IsNullOrWhiteSpace(faction.DefaultStrategyId))
                    {
                        Assert.Contains(faction.DefaultStrategyId, strategyIds);
                    }
                }
            }
        }
    }

    [Fact]
    public void CampaignAndLeaderFiltersNeverLeakAcrossGamesOrDlcs()
    {
        var registry = new FactionPersonaRegistry();

        Assert.Empty(GameCatalog.GetFactions(GameId.Rome2, "wh3_dlc_thrones_of_decay"));
        Assert.Empty(GameCatalog.GetFactions(GameId.Shogun2, "3c_empire_divided"));

        var empDividedFactions = GameCatalog.GetFactions(GameId.Rome2, "3c_empire_divided");
        Assert.Contains(empDividedFactions, f => f.Id == "3c_palmyra");
        Assert.Contains(empDividedFactions, f => f.Id == "3c_rome");
        Assert.DoesNotContain(empDividedFactions, f => f.Id == "gaul_rome");

        var caesarLeaders = GameCatalog.GetLeadersForCampaign(registry, GameId.Rome2, "gaul_caesar");
        Assert.Contains(caesarLeaders, p => p.Id == "r2_gaul_caesar");
        Assert.Contains(caesarLeaders, p => p.Id == "r2_gaul_vercingetorix");
        Assert.DoesNotContain(caesarLeaders, p => p.Id == "r2_3c_zenobia");
        Assert.DoesNotContain(caesarLeaders, p => p.Id == "wh3_karl_franz");

        var shogunFots = GameCatalog.GetFactions(GameId.Shogun2, "sho_fall_of_samurai");
        Assert.Contains(shogunFots, f => f.Id == "sho_fots_satsuma");
        Assert.DoesNotContain(shogunFots, f => f.Id == "sho_oda");
    }

    [Fact]
    public void ComposePromptCombinesHistoricalLeaderAndGeneralStrategyInBothLanguages()
    {
        var registry = new FactionPersonaRegistry();

        var es = registry.ComposePrompt("r2_gaul_caesar", "mercantile_hegemon", ContentLanguage.Es);
        Assert.NotNull(es);
        Assert.Contains("# SOUL — Cayo Julio César", es);
        Assert.Contains("Hegemón comercial", es);
        Assert.Contains("De Bello Gallico", es);

        var en = registry.ComposePrompt("r2_gaul_caesar", "mercantile_hegemon", ContentLanguage.En);
        Assert.NotNull(en);
        Assert.Contains("# SOUL — Gaius Julius Caesar", en);
        Assert.Contains("Mercantile Hegemon", en);
        Assert.Contains("De Bello Gallico", en);

        var traitId = FactionPersonaRegistry.GetCharacterTraitStrategyId("r2_gaul_caesar");
        var withTrait = registry.ComposePrompt("r2_gaul_caesar", traitId, ContentLanguage.Es);
        Assert.NotNull(withTrait);
        Assert.Contains("Clementia et Celeritas", withTrait);

        var dedup = registry.ComposePrompt("pragmatic_diplomat", "pragmatic_diplomat", ContentLanguage.En);
        Assert.NotNull(dedup);
        Assert.DoesNotContain("Active Strategic Doctrine", dedup);

        Assert.Null(registry.ComposePrompt(null, null, ContentLanguage.Es));
    }

    [Fact]
    public void EveryHistoricalLeaderHasSoulProfileAndFiveStrategyOptions()
    {
        var registry = new FactionPersonaRegistry();
        var leaders = registry.All.Where(p => p.Kind == FactionPersonaKind.HistoricalLeader).ToList();
        Assert.NotEmpty(leaders);

        foreach (var leader in leaders)
        {
            Assert.False(string.IsNullOrWhiteSpace(leader.TraitNameEs), $"Missing TraitNameEs for {leader.Id}");
            Assert.False(string.IsNullOrWhiteSpace(leader.TraitPromptEs), $"Missing TraitPromptEs for {leader.Id}");
            Assert.False(string.IsNullOrWhiteSpace(leader.SourceBasisEs), $"Missing SourceBasisEs for {leader.Id}");
            Assert.False(string.IsNullOrWhiteSpace(leader.VoiceStyleEs), $"Missing VoiceStyleEs for {leader.Id}");
            Assert.False(string.IsNullOrWhiteSpace(leader.RedLinesEs), $"Missing RedLinesEs for {leader.Id}");

            var options = registry.GetStrategyOptionsForLeader(leader.Id);
            Assert.Equal(5, options.Count);
            Assert.StartsWith("★ ", options[0].DisplayNameEs, StringComparison.Ordinal);
            Assert.StartsWith("trait:", options[0].Id, StringComparison.Ordinal);
        }

        Assert.Equal(214950, GameLauncher.GetSteamAppId(GameId.Rome2));
        Assert.Equal(1142710, GameLauncher.GetSteamAppId(GameId.Warhammer3));
        Assert.Equal(34330, GameLauncher.GetSteamAppId(GameId.Shogun2));
    }
}
