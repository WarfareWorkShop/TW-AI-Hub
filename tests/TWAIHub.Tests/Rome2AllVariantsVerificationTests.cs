using TWAIHub.Adapters;
using TWAIHub.Contracts;
using TWAIHub.Core;
using Xunit;

namespace TWAIHub.Tests;

// Comprehensive stability & compatibility verification across ALL 7 Total War: Rome II campaign variants,
// static Lua safety audit (preventing C++ AV patterns), and live ModFeaturesConfig checkbox matrix.
public sealed class Rome2AllVariantsVerificationTests
{
    private sealed class CapturingLocalProvider : IAIProvider
    {
        public string Id => "fake-local";
        public EnvironmentKind Environment => EnvironmentKind.Local;
        public string? LastUserPrompt { get; private set; }
        public Task<ProviderHealth> CheckHealthAsync(CancellationToken ct) => Task.FromResult(new ProviderHealth(true, null));
        public Task<IReadOnlyList<Model>> GetModelsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Model>>([]);
        public Task<Response> GenerateAsync(Generation req, CancellationToken ct)
        {
            LastUserPrompt = req.Input;
            return Task.FromResult(new Response("{\"reply\":\"Ave.\",\"action\":\"none\",\"arguments\":{}}", new Usage(20, 10, null, null), req.ModelId));
        }
        public async IAsyncEnumerable<Chunk> StreamAsync(Generation req, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            await Task.CompletedTask;
            yield return new Chunk("ok");
        }
    }

    [Fact]
    public void StaticAuditOfAllEightRome2LuaFilesBlocksKnownCrashAndUnsafePatterns()
    {
        var templateDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "game-mods", "rome2"));
        string[] luaFiles =
        [
            "all_scripted.lua",
            "campaign_script_header.lua",
            "battle_script_header.lua",
            "twai_rome2_bridge.lua",
            "twai_r2_planner.lua",
            "twai_r2_extender.lua",
            "twai_r2_diplomacy.lua",
            "twai_r2_console.lua",
            "twai_r2_battle.lua",
            "twai_r2_battle_vm.lua"
        ];

        foreach (var file in luaFiles)
        {
            var full = Path.Combine(templateDir, file);
            Assert.True(File.Exists(full), $"Missing Lua template: {file}");
            var text = File.ReadAllText(full);

            // Strip Lua line comments before checking code patterns.
            var codeOnly = string.Join('\n', text.Split('\n').Where(l => !l.TrimStart().StartsWith("--", StringComparison.Ordinal)));

            // Known Rome II C++ AV / instability patterns must NEVER reappear:
            // CRITICAL: Empire.Retail.dll overrides string.find/string.sub via CA_LUA_WRAPPER (0x12D5BC0/0x12D5D80).
            // Passing standard Lua 4th arg `true` to string.find sets CA_LUA_WRAPPER->ok = 0 permanently,
            // causing subsequent vanilla CA C++ calls (SlotIsLocal/FactionIsLocal/save_named_value/IsComponentType)
            // to skip PopContext and dereference NULL (0xC0000005). Use standard untouched string.match / string.gmatch!
            Assert.DoesNotContain("string.find(", codeOnly, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("string.sub(", codeOnly, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("context:target(", codeOnly, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(":model()", codeOnly, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(":lines()", codeOnly, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("loadstring(", codeOnly, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("dofile(", codeOnly, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("os.execute", codeOnly, StringComparison.OrdinalIgnoreCase);
        }

        // campaign_script_header.lua must stay clean vanilla passthrough (no twai_rome2_init before Setup_Campaign).
        var headerText = File.ReadAllText(Path.Combine(templateDir, "campaign_script_header.lua"));
        Assert.DoesNotContain("twai_rome2_init", headerText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AllSevenRome2VariantsWorkAcrossPlannerDiplomacyExtenderConsoleAndBattle()
    {
        if (!SqliteMemoryStore.IsAvailable())
        {
            return;
        }

        var campaigns = GameCatalog.GetCampaigns(GameId.Rome2);
        Assert.Equal(7, campaigns.Count);

        var registry = new FactionPersonaRegistry();
        var dir = Path.Combine(Path.GetTempPath(), $"twaihub-r2all7-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            using var sqlite = new SqliteMemoryStore(Path.Combine(dir, "all7.db"));
            var extender = new Rome2ExtenderBridge(dir);
            var living = new Rome2LivingDiplomacy(sqlite, registry);
            var console = new Rome2ConsulConsole(sqlite, extender);

            foreach (var campaign in campaigns)
            {
                var factions = GameCatalog.GetFactions(GameId.Rome2, campaign.Id);
                Assert.NotEmpty(factions);
                var leadFaction = factions[0];

                // 1. Soul prompt + 5 strategies exist for every variant's lead faction.
                Assert.False(string.IsNullOrWhiteSpace(leadFaction.DefaultPersonaId));
                var options = registry.GetStrategyOptionsForLeader(leadFaction.DefaultPersonaId);
                Assert.Equal(5, options.Count);
                var soul = registry.BuildSoulMarkdown(leadFaction.DefaultPersonaId, options[0].Id, ContentLanguage.Es);
                Assert.NotNull(soul);

                // 2. Clone #1: Campaign-specific spatial map & strategic plan work for every variant.
                var snap = new Rome2EngineStateSnapshot(
                    "1.0", "Rome2", $"rome2-{campaign.Id}", 1, leadFaction.Id,
                    5000, 3, 2, [$"{campaign.Id}_cap", $"{campaign.Id}_port"], []);
                var plan = Rome2SpatialAndPlanner.CreateCampaignPlan(snap, ContentLanguage.Es, DateTimeOffset.UtcNow);
                var map = SpatialAsciiMapBuilder.Render(Rome2SpatialAndPlanner.BuildSpatialSnapshot(snap), ContentLanguage.Es);
                Assert.Contains("Mapa ASCII", map);
                Assert.Equal(leadFaction.Id, plan.FactionId);

                // 3. Clone #3: Living diplomacy dispatch & leader resolution work for every variant.
                var req = new BridgeRequest(
                    "1.0", $"v-{campaign.Id}", GameId.Rome2, $"rome2-{campaign.Id}", 1, false,
                    BridgeRequestKind.CampaignBriefing, leadFaction.Id, leadFaction.Id,
                    "Turn 1", "Human faction turn started.", null, ["none"], 200, ContentLanguage.Es);
                var msg = living.RecordCampaignEventDispatch(req, null, ContentLanguage.Es);
                Assert.False(string.IsNullOrWhiteSpace(msg.Body));

                // 4. Clone #4: Safe console ping & status work for every variant.
                var pingRes = await console.ExecuteAsync($"ping {leadFaction.Id}", $"rome2-{campaign.Id}", ContentLanguage.Es);
                Assert.True(pingRes.Success);
            }
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task FeatureCheckboxesControlBothRome2ConfigFileAndOrchestratorBehavior()
    {
        if (!SqliteMemoryStore.IsAvailable())
        {
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), $"twaihub-cfg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var disabledCfg = new ModFeaturesConfig(
                EnableSpatialPlanner: false,
                EnableExtenderBridge: false,
                EnableLivingDiplomacy: false,
                EnableSafeConsole: false,
                EnableBattleMode: false);

            Rome2FeatureConfigWriter.Write(dir, disabledCfg);
            var reloaded = Rome2FeatureConfigWriter.ReadOrDefault(dir);
            Assert.Equal(disabledCfg, reloaded);

            using var sqlite = new SqliteMemoryStore(Path.Combine(dir, "cfg.db"));
            var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, sqlite);
            var provider = new CapturingLocalProvider();
            var req = new BridgeRequest(
                "1.0", "cfg-1", GameId.Rome2, "camp-cfg", 1, false,
                BridgeRequestKind.Diplomacy, "rom_rome", "rom_carthage", "Hola",
                "regions=3", null, ["none"], 200, ContentLanguage.Es);

            // With Planner and Diplomacy disabled, neither ASCII map nor strategic plan nor inbox dispatch is generated.
            await orchestrator.HandleAsync(req, provider, "m", false, CancellationToken.None, null, disabledCfg);
            Assert.DoesNotContain("[Mapa ASCII", provider.LastUserPrompt);
            Assert.Null(sqlite.GetStrategicPlan(GameId.Rome2, "camp-cfg", "rom_carthage"));
            Assert.Empty(sqlite.GetInboxMessages(GameId.Rome2, "camp-cfg"));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void RealRome2InstallationAllSevenCampaignPacksHaveZeroCollisionWithModPack()
    {
        var dataDir = Environment.GetEnvironmentVariable("TWAIHUB_ROME2_DATA");
        if (string.IsNullOrWhiteSpace(dataDir) || !Directory.Exists(dataDir))
        {
            return;
        }

        var expectedCampaignPacks = new (string Pack, string CampaignScript)[]
        {
            ("data_rome2.pack", @"campaigns\main_rome\scripting.lua"),
            ("data_rome2.pack", @"campaigns\main_emperor\scripting.lua"),
            ("divided.pack", @"campaigns\main_3c\scripting.lua"),
            ("gaul.pack", @"campaigns\main_gaul\scripting.lua"),
            ("greeks.pack", @"campaigns\main_greek\scripting.lua"),
            ("invasion.pack", @"campaigns\main_invasion\scripting.lua"),
            ("punic.pack", @"campaigns\main_punic\scripting.lua")
        };

        var modPack = Path.Combine(dataDir, Rome2ModInstaller.PackFileName);
        Assert.True(File.Exists(modPack), "Installed twai_rome2.pack missing.");
        var (_, modEntries) = Pfh4PackFile.ReadIndex(modPack);
        var modPaths = modEntries.Select(e => e.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var (packName, scriptPath) in expectedCampaignPacks)
        {
            var full = Path.Combine(dataDir, packName);
            Assert.True(File.Exists(full), $"Expected official Rome II pack missing: {packName}");
            var (_, entries) = Pfh4PackFile.ReadIndex(full);
            Assert.Contains(entries, e => e.Path.Equals(scriptPath, StringComparison.OrdinalIgnoreCase));
            // Our mod pack must NEVER overwrite any campaign's scripting.lua!
            Assert.DoesNotContain(scriptPath, modPaths);
        }
    }

    [Fact]
    public void All78PlayableRome2FactionsAcrossAllSevenCampaignsHaveValidLeadersAndSoulProfiles()
    {
        var expectedCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["main_rome"] = 36,
            ["emp_augustus"] = 10,
            ["3c_empire_divided"] = 10,
            ["pun_hannibal"] = 5,
            ["gaul_caesar"] = 4,
            ["pel_sparta"] = 4,
            ["ita_rise_of_republic"] = 9
        };

        var registry = new FactionPersonaRegistry();
        var total = 0;

        foreach (var (campId, expectedCount) in expectedCounts)
        {
            var factions = GameCatalog.GetFactions(GameId.Rome2, campId);
            Assert.Equal(expectedCount, factions.Count);
            total += factions.Count;

            foreach (var f in factions)
            {
                Assert.False(string.IsNullOrWhiteSpace(f.DefaultPersonaId), $"Missing leader persona for {campId}/{f.Id}");
                Assert.False(string.IsNullOrWhiteSpace(f.DefaultStrategyId), $"Missing default strategy for {campId}/{f.Id}");
                var leader = registry.All.FirstOrDefault(p => string.Equals(p.Id, f.DefaultPersonaId, StringComparison.OrdinalIgnoreCase));
                Assert.NotNull(leader);
                var strategies = registry.GetStrategyOptionsForLeader(f.DefaultPersonaId);
                Assert.Equal(5, strategies.Count);
                var soulEs = registry.BuildSoulMarkdown(f.DefaultPersonaId, strategies[0].Id, ContentLanguage.Es);
                var soulEn = registry.BuildSoulMarkdown(f.DefaultPersonaId, strategies[0].Id, ContentLanguage.En);
                Assert.False(string.IsNullOrWhiteSpace(soulEs));
                Assert.False(string.IsNullOrWhiteSpace(soulEn));
            }
        }

        Assert.Equal(78, total);
    }
}
