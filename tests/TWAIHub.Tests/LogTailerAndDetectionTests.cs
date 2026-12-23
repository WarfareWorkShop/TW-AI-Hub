using TWAIHub.Adapters;
using TWAIHub.Contracts;
using Xunit;

namespace TWAIHub.Tests;

public sealed class LogTailerAndDetectionTests
{
    [Fact]
    public async Task ScriptLogTailerReadsIncrementalPartialRotatedAndSkipsStatusLines()
    {
        var logFile = Path.Combine(Path.GetTempPath(), $"twaihub-log-{Guid.NewGuid():N}.txt");
        try
        {
            var tailer = new ScriptLogTailer(logFile, startAtEnd: false);
            await File.WriteAllTextAsync(logFile,
                "[TWAI_WH3] MULTIPLAYER_DISABLED\n" +
                "[TWAI_WH3] {bad json\n" +
                "[TWAI_WH3] {\"turn\":5,\"kind\":\"CampaignBriefing\",\"playerFaction\":\"emp\"");

            // Partial line must not be emitted yet.
            Assert.Empty(tailer.ReadNewMarkers(ContentLanguage.En));
            Assert.Equal(1, tailer.InvalidLineCount);

            await File.AppendAllTextAsync(logFile, "}\n");
            var firstBatch = tailer.ReadNewMarkers(ContentLanguage.En);
            var marker = Assert.Single(firstBatch);
            Assert.Equal(GameId.Warhammer3, marker.Game);
            Assert.Equal(5, marker.Request.Turn);
            Assert.Equal("emp", marker.Request.PlayerFaction);
            Assert.Equal(ContentLanguage.En, marker.Request.Language);

            // Simulate log truncation / rotation on game restart.
            await File.WriteAllTextAsync(logFile,
                "[TWAI_ATTILA] {\"turn\":2,\"playerFaction\":\"wre\"}\n");
            var rotatedBatch = tailer.ReadNewMarkers(ContentLanguage.Es);
            var attilaMarker = Assert.Single(rotatedBatch);
            Assert.Equal(GameId.Attila, attilaMarker.Game);
            Assert.Equal(2, attilaMarker.Request.Turn);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    [Fact]
    public void GameInstallationDetectorParsesVdfAndSupportsManualOverride()
    {
        const string sampleVdf = """
            "libraryfolders"
            {
                "0"
                {
                    "path"		"C:\\Program Files (x86)\\Steam"
                }
                "1"
                {
                    "path"		"E:\\SteamLibrary"
                }
            }
            """;

        var paths = GameInstallationDetector.ParseLibraryFoldersVdf(sampleVdf);
        Assert.Equal(2, paths.Count);
        Assert.Equal(@"C:\Program Files (x86)\Steam", paths[0]);
        Assert.Equal(@"E:\SteamLibrary", paths[1]);

        var root = Path.Combine(Path.GetTempPath(), $"twaihub-steam-{Guid.NewGuid():N}");
        var wh3Dir = Path.Combine(root, "steamapps", "common", "Total War WARHAMMER III");
        var manualDir = Path.Combine(root, "custom_rome2");
        Directory.CreateDirectory(wh3Dir);
        Directory.CreateDirectory(manualDir);
        File.WriteAllText(Path.Combine(wh3Dir, "Warhammer3.exe"), string.Empty);

        try
        {
            var detected = GameInstallationDetector.DetectFromLibraries(
                [root],
                new Dictionary<GameId, string> { [GameId.Rome2] = manualDir });

            Assert.Equal(2, detected.Count);
            var wh3 = detected.Single(g => g.Game == GameId.Warhammer3);
            Assert.True(wh3.ExecutableExists);
            Assert.Equal("steam-auto", wh3.DetectionSource);

            var r2 = detected.Single(g => g.Game == GameId.Rome2);
            Assert.False(r2.ExecutableExists);
            Assert.Equal("manual", r2.DetectionSource);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ModProfileManagerPersistsAndReloadsProfiles()
    {
        var file = Path.Combine(Path.GetTempPath(), $"twaihub-profiles-{Guid.NewGuid():N}.json");
        try
        {
            var mgr = new ModProfileManager();
            var profile = mgr.GetOrDefault(GameId.ThreeKingdoms, ContentLanguage.En) with
            {
                PreferredProviderId = "lmstudio",
                PreferredModelId = "qwen2.5",
                CampaignTokenBudget = 50_000
            };
            mgr.Set(profile);
            await mgr.SaveToFileAsync(file);

            var loaded = new ModProfileManager();
            await loaded.LoadFromFileAsync(file);
            var restored = loaded.GetOrDefault(GameId.ThreeKingdoms);
            Assert.Equal("lmstudio", restored.PreferredProviderId);
            Assert.Equal("qwen2.5", restored.PreferredModelId);
            Assert.Equal(50_000, restored.CampaignTokenBudget);
            Assert.Equal(ContentLanguage.En, restored.Language);
        }
        finally
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }

    [Fact]
    public void AllSixGameAdaptersAreRegisteredWithConsistentCapabilities()
    {
        Assert.Equal(6, DefaultAdapters.All.Count);
        foreach (var game in Enum.GetValues<GameId>())
        {
            Assert.Contains(DefaultAdapters.All, a => a.Game == game);
        }

        Assert.False(DefaultAdapters.All.Single(a => a.Game == GameId.Shogun2).Capabilities.SupportsInGameActionProposals);
        Assert.True(DefaultAdapters.All.Single(a => a.Game == GameId.Attila).Capabilities.SupportsInGameActionProposals);
        Assert.True(DefaultAdapters.All.Single(a => a.Game == GameId.ThreeKingdoms).Capabilities.SupportsInGameActionProposals);
        Assert.True(DefaultAdapters.All.Single(a => a.Game == GameId.TroyPharaoh).Capabilities.SupportsInGameActionProposals);
    }

    [Fact]
    public void GameCatalogFiltersFactionsAndPersonasStrictlyByGame()
    {
        var registry = new TWAIHub.Core.FactionPersonaRegistry();
        foreach (var game in Enum.GetValues<GameId>())
        {
            Assert.NotEmpty(GameCatalog.GetFactions(game));
            var personas = GameCatalog.GetPersonasForGame(registry, game);
            Assert.All(personas, p => Assert.True(p.Game is null || p.Game == game));
            Assert.Contains("Actions:", GameCatalog.GetCapabilitiesSummary(game, ContentLanguage.En));
            Assert.Contains("Acciones:", GameCatalog.GetCapabilitiesSummary(game, ContentLanguage.Es));
        }

        var rome2Factions = GameCatalog.GetFactions(GameId.Rome2);
        Assert.Contains(rome2Factions, f => f.Id == "rom_rome");
        Assert.DoesNotContain(rome2Factions, f => f.Id.StartsWith("wh_", StringComparison.Ordinal));

        var rome2Personas = GameCatalog.GetPersonasForGame(registry, GameId.Rome2);
        Assert.Contains(rome2Personas, p => p.Id == "rome2_senate");
        Assert.DoesNotContain(rome2Personas, p => p.Id == "wh3_karaz_a_karak");
        Assert.DoesNotContain(rome2Personas, p => p.Id == "shogun2_daimyo");
    }

    [Fact]
    public void ProviderFactoryValidatesAndAppliesCustomLocalServerUrls()
    {
        Assert.Equal("http://192.168.1.50:1234/v1", TWAIHub.Providers.ProviderFactory.NormalizeAndValidateUrl(" http://192.168.1.50:1234/v1/ "));
        Assert.Equal("https://ai.example.local/v1", TWAIHub.Providers.ProviderFactory.NormalizeAndValidateUrl("https://ai.example.local/v1"));
        Assert.Throws<ArgumentException>(() => TWAIHub.Providers.ProviderFactory.NormalizeAndValidateUrl("ftp://invalid:1234"));
        Assert.Throws<ArgumentException>(() => TWAIHub.Providers.ProviderFactory.NormalizeAndValidateUrl("not-a-url"));
    }
}
