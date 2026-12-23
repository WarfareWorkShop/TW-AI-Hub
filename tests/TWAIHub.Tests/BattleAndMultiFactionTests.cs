using TWAIHub.Adapters;
using TWAIHub.Contracts;
using TWAIHub.Core;
using Xunit;

namespace TWAIHub.Tests;

// Tests for v1.0.0: Battle Levels 1-3, Level 2 Probe tailer, Ally vs Enemy stealth voice rule,
// Dynamic Multi-Faction hot-swap router, and battle chronicle persistence in SQLite.
public sealed class BattleAndMultiFactionTests
{
    private sealed class FakeBattleProvider(string jsonReply) : IAIProvider
    {
        public string Id => "fake-local";
        public EnvironmentKind Environment => EnvironmentKind.Local;
        public Task<ProviderHealth> CheckHealthAsync(CancellationToken ct) => Task.FromResult(new ProviderHealth(true, null));
        public Task<IReadOnlyList<Model>> GetModelsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Model>>([]);
        public Task<Response> GenerateAsync(Generation request, CancellationToken ct) =>
            Task.FromResult(new Response(jsonReply, new Usage(80, 30, null, null), request.ModelId));
        public async IAsyncEnumerable<Chunk> StreamAsync(Generation request, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            await Task.CompletedTask;
            yield return new Chunk(jsonReply);
        }
    }

    [Fact]
    public void DynamicFactionRouterSupportsLiveHotSwapAndMultiFactionIsolation()
    {
        var router = new DynamicFactionRouter();
        router.SetActiveFallback(new FactionAiAssignment(GameId.Rome2, "gaul_rome", AiAlignmentRole.Ally, "r2_gaul_caesar", null, "lmstudio", "qwen4-35b-a3b"));
        router.UpsertAssignment(new FactionAiAssignment(GameId.Rome2, "gaul_arverni", AiAlignmentRole.Enemy, "r2_gaul_vercingetorix", "cautious_guardian", "lmstudio", "qwen4-35b-a3b"));

        var enemy = router.Resolve(GameId.Rome2, "gaul_arverni");
        Assert.NotNull(enemy);
        Assert.Equal(AiAlignmentRole.Enemy, enemy!.Role);
        Assert.Equal("r2_gaul_vercingetorix", enemy.LeaderPersonaId);

        // Hot-swap Arverni to Ally dynamically while game is running.
        router.UpsertAssignment(enemy with { Role = AiAlignmentRole.Ally });
        Assert.Equal(AiAlignmentRole.Ally, router.Resolve(GameId.Rome2, "gaul_arverni")!.Role);
        Assert.Single(router.GetAll(GameId.Rome2));
        Assert.Empty(router.GetAll(GameId.Warhammer3));
    }

    [Fact]
    public void VoiceStealthRuleSilencesEnemyAndAllowsAlly()
    {
        var enabled = new VoiceSettings(VoiceProviderKind.LocalAiModel, "local-tts-model", null, true);
        Assert.True(VoiceSynthesisService.ShouldSpeak(AiAlignmentRole.Ally, enabled));
        Assert.False(VoiceSynthesisService.ShouldSpeak(AiAlignmentRole.Enemy, enabled));

        var disabled = new VoiceSettings(VoiceProviderKind.None, null, null, false);
        Assert.False(VoiceSynthesisService.ShouldSpeak(AiAlignmentRole.Ally, disabled));
    }

    [Fact]
    public async Task BattleAdvisorEnforcesStealthForEnemyLogsDebugAndPersistsPostBattleChronicle()
    {
        if (!SqliteMemoryStore.IsAvailable())
        {
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), $"twaihub-battle-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            using var sqlite = new SqliteMemoryStore(Path.Combine(dir, "b.db"));
            var advisor = new BattleAdvisorService(sqlite);
            var provider = new FakeBattleProvider("{\"directive\":\"FLANK_LEFT\",\"reply\":\"Send cavalry to envelop the left wing.\"}");
            var voice = new VoiceSettings(VoiceProviderKind.WindowsNative, null, null, true);

            // Enemy AI directive MUST stay silent aloud yet be logged to battle_debug_log!
            var enemyEv = new BattleEventEnvelope("1.0", "b-1", GameId.Rome2, "BattleDeploymentPhaseCommenced", "gaul_arverni", "gaul_rome", "Deployment started", 0, false);
            var enemyRes = await advisor.HandleBattleEventAsync(
                enemyEv, AiAlignmentRole.Enemy, provider, "qwen4", false, "r2_gaul_vercingetorix", null, voice, ContentLanguage.En, CancellationToken.None);

            Assert.Equal("FLANK_LEFT", enemyRes.DirectiveCode);
            Assert.False(enemyRes.ShouldSpeakAloud);
            Assert.True(enemyRes.LoggedToDebug);

            // Ally AI directive speaks aloud and BattleCompleted writes chronicle to memory & inbox.
            var allyEv = new BattleEventEnvelope("1.0", "b-2", GameId.Rome2, "BattleCompleted", "gaul_rome", "gaul_arverni", "Victory in Gaul", 420, false);
            var allyRes = await advisor.HandleBattleEventAsync(
                allyEv, AiAlignmentRole.Ally, provider, "qwen4", false, "r2_gaul_caesar", null, voice, ContentLanguage.En, CancellationToken.None);

            Assert.True(allyRes.ShouldSpeakAloud);

            var debugLog = sqlite.GetBattleDebugLog(GameId.Rome2);
            Assert.Equal(2, debugLog.Count);
            Assert.Contains(debugLog, d => d.Role == AiAlignmentRole.Enemy && !d.SpokeAloud && d.Directive == "FLANK_LEFT");
            Assert.Contains(debugLog, d => d.Role == AiAlignmentRole.Ally && d.SpokeAloud);

            Assert.NotEmpty(sqlite.GetInboxMessages(GameId.Rome2));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task BattleLogTailerReadsEventsAndLevel2ProbeJson()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"twaihub-bprobe-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var tailer = new BattleLogTailer(dir, startAtEnd: false);
            await File.WriteAllTextAsync(tailer.BattleProbePath,
                "{\"version\":\"0.6.0\",\"gameMode\":\"__lib_type_battle\",\"ioOpen\":true,\"hasEmpireBattle\":true,\"hasBattleManager\":false,\"hasScriptAiPlanner\":false,\"hasConditions\":true,\"hasEffect\":true,\"canLoadBattleHeader\":false,\"rawNotes\":\"trigger=BattleDeploymentPhaseCommenced\"}");

            var probe = tailer.ReadProbeReport();
            Assert.NotNull(probe);
            Assert.True(probe!.IoOpen);
            Assert.True(probe.HasEmpireBattle);
            Assert.False(probe.HasScriptAiPlanner);

            await File.WriteAllTextAsync(tailer.BattleLogPath,
                "[TWAI_R2_BATTLE] BATTLE_MODULE_READY listeners=13\n" +
                "[TWAI_R2_BATTLE] {\"protocolVersion\":\"1.0\",\"eventId\":\"r2b-1\",\"game\":\"Rome2\",\"eventType\":\"BattleCommandingUnitRouts\",\"factionId\":\"gaul_rome\",\"opponentFactionId\":\"gaul_arverni\",\"summary\":\"General routing\",\"elapsedSeconds\":95,\"isMultiplayer\":false}\n");

            var events = tailer.ReadNewEvents();
            var ev = Assert.Single(events);
            Assert.Equal("BattleCommandingUnitRouts", ev.EventType);
            Assert.Equal(95, ev.ElapsedSeconds);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SpeechSanitizerAndDirectiveParserStripMarkdownJsonAndEmojis()
    {
        // 1. Bold markdown
        Assert.Equal("¡Formar y avanzar!", VoiceSynthesisService.SanitizeForSpeech("**¡Formar y avanzar!**"));

        // 2. Fenced JSON without "reply" key -> extracts clean status, zero braces or backticks
        var fencedJson = "```json\n{\n \"event\": \"Evento de batalla\",\n \"status\": \"Main battle engagement has begun.\"\n}\n```";
        var (dir1, rep1) = BattleAdvisorService.ParseDirective(fencedJson);
        Assert.Equal("ADVISE_ONLY", dir1);
        Assert.Equal("Main battle engagement has begun.", rep1);
        Assert.DoesNotContain("{", rep1);
        Assert.DoesNotContain("`", rep1);

        // 3. Markdown headings + emoji + **Respuesta:** -> extracts only natural spoken commander line
        var mdBlock = "# ⚔️ EVENTO: COMIENZO DEL ENFRENTAMIENTO\n\n**Estado:** La fase principal.\n\n**Respuesta:** La orden es clara — concentramos el fuego. Roma no se detiene.";
        var (_, rep2) = BattleAdvisorService.ParseDirective(mdBlock);
        Assert.Equal("La orden es clara, concentramos el fuego. Roma no se detiene.", rep2);
        Assert.DoesNotContain("#", rep2);
        Assert.DoesNotContain("*", rep2);
        Assert.DoesNotContain("⚔", rep2);
    }

    [Fact]
    public async Task Level2LiveBattleTelemetryDirectivesAndTenFilePackWorkEndToEnd()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"twaihub-l2-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var tailer = new BattleLogTailer(dir, startAtEnd: false);
            await File.WriteAllTextAsync(tailer.BattleStatePath,
                "{\"version\":\"1.2.0-beta\",\"phase\":\"battle\",\"elapsedSeconds\":142,\"level2Active\":true," +
                "\"player\":{\"total\":12,\"active\":10,\"routing\":2,\"infantry\":6,\"missile\":2,\"cavalry\":2,\"avgHealthPct\":81,\"centerX\":120,\"centerZ\":-40,\"generalAlive\":true,\"generalHealthPct\":92}," +
                "\"enemy\":{\"total\":14,\"active\":11,\"routing\":3,\"infantry\":7,\"missile\":2,\"cavalry\":2,\"avgHealthPct\":74,\"centerX\":140,\"centerZ\":180,\"generalAlive\":true,\"generalHealthPct\":85}}");

            var state = tailer.ReadLiveBattleState();
            Assert.NotNull(state);
            Assert.True(state!.Level2Active);
            Assert.Equal("battle", state.Phase);
            Assert.Equal(10, state.Player!.Active);
            Assert.Equal(11, state.Enemy!.Active);

            var summaryEs = state.FormatSummary(ContentLanguage.Es);
            var summaryEn = state.FormatSummary(ContentLanguage.En);
            Assert.Contains("Nivel 2", summaryEs, StringComparison.Ordinal);
            Assert.Contains("Level 2", summaryEn, StringComparison.Ordinal);
            Assert.Contains("10/12", summaryEs, StringComparison.Ordinal);
            Assert.Contains("11/14", summaryEn, StringComparison.Ordinal);

            Assert.Contains("WITHDRAW_REFORM", BattleAdvisorService.AllowedDirectives);
            Assert.Contains("SKIRMISH", BattleAdvisorService.AllowedDirectives);
            Assert.Contains("RELEASE_AI", BattleAdvisorService.AllowedDirectives);

            // Verify overhaul-safe PFH4 pack includes twaihub\twai_r2_battle_vm.lua (8 Lua files total, zero header overrides).
            var templateDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "game-mods", "rome2"));
            var packPath = Path.Combine(dir, "twai_rome2.pack");
            Rome2ModInstaller.BuildPack(templateDir, packPath);
            var (_, entries) = Pfh4PackFile.ReadIndex(packPath);
            Assert.Equal(8, entries.Count);
            Assert.Contains(entries, e => e.Path.Equals("twaihub\\twai_r2_battle_vm.lua", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Rome2OverhaulDetectorRecognizesDeiParaBellumRadiousAndTwaiLevel2Overlap()
    {
        var packs = new[]
        {
            @"data\twai_rome2.pack",
            @"workshop\214950\111\divide_et_impera_part1.pack",
            @"workshop\214950\222\para_bellum_campaign.pack",
            @"workshop\214950\333\radious_total_war_mod.pack",
            @"workshop\214950\444\twai_rome2_battle.pack"
        };

        var detected = Rome2OverhaulDetector.DetectFromPackPaths(packs);
        Assert.Equal(4, detected.Count);
        Assert.True(detected.Single(d => d.Id == "dei").CompatibleWithBattleLevel2);
        Assert.True(detected.Single(d => d.Id == "parabellum").CompatibleWithBattleLevel2);
        Assert.True(detected.Single(d => d.Id == "radious").CompatibleWithBattleLevel2);
        Assert.False(detected.Single(d => d.Id == "twai_battle").CompatibleWithBattleLevel2);

        var reportEs = Rome2OverhaulDetector.FormatReport(detected, ContentLanguage.Es);
        var reportEn = Rome2OverhaulDetector.FormatReport(detected, ContentLanguage.En);
        Assert.Contains("Divide et Impera", reportEs, StringComparison.Ordinal);
        Assert.Contains("L2=DISABLE_IN_HUB", reportEn, StringComparison.Ordinal);
    }
}
