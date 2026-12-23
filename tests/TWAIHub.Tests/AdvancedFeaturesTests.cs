using System.Runtime.CompilerServices;
using TWAIHub.Adapters;
using TWAIHub.Contracts;
using TWAIHub.Core;
using Xunit;

namespace TWAIHub.Tests;

public sealed class AdvancedFeaturesTests
{
    private sealed class FakeAiProvider(string reply) : IAIProvider
    {
        public string Id => "ollama";
        public EnvironmentKind Environment => EnvironmentKind.Local;
        public Generation? LastGeneration { get; private set; }
        public Task<ProviderHealth> CheckHealthAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new ProviderHealth(true, null));
        public Task<IReadOnlyList<Model>> GetModelsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Model>>([]);
        public Task<Response> GenerateAsync(Generation request, CancellationToken cancellationToken)
        {
            LastGeneration = request;
            return Task.FromResult(new Response(reply, new Usage(30, 15, null, null), request.ModelId));
        }
        public async IAsyncEnumerable<Chunk> StreamAsync(Generation request, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.Yield();
            yield return new Chunk(reply);
        }
    }

    [Fact]
    public void SpatialAsciiMapBuilderRespectsFogOfWarAndBilingualLabels()
    {
        var snapshot = new SpatialSnapshot(
            GameId.Rome2,
            "c1",
            "rom_rome",
            10,
            5,
            [
                new SpatialNode("1", "Roma", 1, 1, "rom_rome", "capital", true),
                new SpatialNode("2", "Carthago", 6, 3, "rom_carthage", "capital", true),
                new SpatialNode("3", "Hidden", 8, 4, "rom_carthage", "army", false)
            ]);

        var es = SpatialAsciiMapBuilder.Render(snapshot, ContentLanguage.Es);
        Assert.Contains("Ocultos por niebla: 1", es);
        Assert.Contains("C", es);
        Assert.Contains("c", es);
        Assert.DoesNotContain("Hidden", es);

        var en = SpatialAsciiMapBuilder.Render(snapshot, ContentLanguage.En);
        Assert.Contains("Fog-hidden: 1", en);
        Assert.Contains("Legend:", en);
    }

    [Fact]
    public void StrategicPlannerTriggersUrgentAndScheduledReplans()
    {
        var planner = new StrategicPlanner(reviewIntervalTurns: 5);
        var now = new DateTimeOffset(2026, 12, 22, 22, 0, 0, TimeSpan.Zero);
        var plan = planner.CreateInitialPlan(GameId.Attila, "att-1", "att_fact_wre", "Defensive", "Hold the Rhine", ["Fortify"], 1, now);
        Assert.Equal(6, plan.NextReviewTurn);
        Assert.False(plan.NeedsReplan);

        var scheduled = StrategicPlanner.FlagReplanIfNeeded(plan, 6, null, now);
        Assert.True(scheduled.NeedsReplan);

        var urgent = StrategicPlanner.FlagReplanIfNeeded(plan, 2, "Capital lost", now);
        Assert.True(urgent.NeedsReplan);
        Assert.Equal("Capital lost", urgent.ReplanReason);

        var reviewed = planner.CompleteReview(urgent, 2, "Vengeful", "Retake capital", ["Rally legions"], now);
        Assert.False(reviewed.NeedsReplan);
        Assert.Equal(7, reviewed.NextReviewTurn);
    }

    [Fact]
    public async Task OrchestratorTracksBrokenPromisesReplansAndCreatesProactiveInbox()
    {
        if (!SqliteMemoryStore.IsAvailable())
        {
            return;
        }

        var dbPath = Path.Combine(Path.GetTempPath(), $"twaihub-adv-{Guid.NewGuid():N}.db");
        try
        {
            using var sqlite = new SqliteMemoryStore(dbPath);
            var now = DateTimeOffset.UtcNow;
            sqlite.SavePromise(new DiplomaticPromise(
                "prm-1", GameId.Rome2, "camp-r2", "rom_rome", "rom_carthage",
                PromiseKind.Peace, 1, 10, PromiseStatus.Active, "Truce of Sicily", now));
            sqlite.SaveStrategicPlan(new StrategicPlanner().CreateInitialPlan(
                GameId.Rome2, "camp-r2", "rom_carthage", "Mercantile", "Trade safely", ["Keep peace"], 1, now));

            var provider = new FakeAiProvider("{\"reply\":\"¡Traición en Sicilia!\",\"action\":\"none\",\"arguments\":{}}");
            var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, sqlite);
            var warReq = new BridgeRequest(
                "1.0", "msg-war-1", GameId.Rome2, "camp-r2", 3, false,
                BridgeRequestKind.EventDialogue, "rom_rome", "rom_carthage",
                "We march on Carthage.", "War declared between rom_rome and rom_carthage.");

            var resp = await orchestrator.HandleAsync(warReq, provider, "test-model", false, CancellationToken.None);
            Assert.Equal(BridgeStatus.Ok, resp.Status);
            Assert.Contains("Truce of Sicily", provider.LastGeneration!.Input);

            var updatedPromise = Assert.Single(sqlite.GetPromises(GameId.Rome2, "camp-r2"));
            Assert.Equal(PromiseStatus.Broken, updatedPromise.Status);

            var updatedPlan = sqlite.GetStrategicPlan(GameId.Rome2, "camp-r2", "rom_carthage");
            Assert.NotNull(updatedPlan);
            Assert.True(updatedPlan!.NeedsReplan);

            var inbox = Assert.Single(sqlite.GetInboxMessages(GameId.Rome2, "camp-r2"));
            Assert.Equal(InboxMessageKind.Warning, inbox.Kind);
            Assert.Equal(InboxStatus.Unread, inbox.Status);
        }
        finally
        {
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public void TwaseBridgeContractDetectsInstalledExtenderAndSerializesEnvelopes()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"twaihub-twase-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "Attila.exe"), string.Empty);
            var missing = TwaseBridgeContract.Detect(dir);
            Assert.True(missing.AttilaFound);
            Assert.False(missing.TwaseInstalled);

            File.WriteAllText(Path.Combine(dir, "twase.dll"), string.Empty);
            var found = TwaseBridgeContract.Detect(dir);
            Assert.True(found.TwaseInstalled);

            var env = new TwaseActionEnvelope("1.0", "m1", "att-1", 4, "att_fact_wre", "propose_peace", "att_fact_huns", "{}");
            var json = TwaseBridgeContract.SerializeEnvelope(env);
            Assert.Contains("\"actionType\":\"propose_peace\"", json);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task SafeCampaignConsoleRunsWhitelistedCommandsAndBlocksArbitraryEval()
    {
        if (!SqliteMemoryStore.IsAvailable())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), $"twaihub-con-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            using var sqlite = new SqliteMemoryStore(Path.Combine(root, "console.db"));
            var writer = new Rome2CommandWriter(root);
            var console = new SafeCampaignConsole(sqlite, writer);

            var help = await console.ExecuteAsync("help", GameId.Rome2, "c1", ContentLanguage.En);
            Assert.True(help.Success);

            var map = await console.ExecuteAsync("map", GameId.Rome2, "c1", ContentLanguage.Es);
            Assert.True(map.Success);
            Assert.Contains("Mapa ASCII", map.Output);

            var prm = await console.ExecuteAsync("promise rom_rome rom_carthage Peace 10 Sicily truce", GameId.Rome2, "c1", ContentLanguage.En);
            Assert.True(prm.Success);

            var war = await console.ExecuteAsync("war rom_rome rom_carthage", GameId.Rome2, "c1", ContentLanguage.En);
            Assert.True(war.Success);
            Assert.Contains("Broken promises: 1", war.Output);
            Assert.Contains("ACTION|", await File.ReadAllTextAsync(writer.CommandsPath));

            var eval = await console.ExecuteAsync("eval os.execute('calc')", GameId.Rome2, "c1", ContentLanguage.En);
            Assert.False(eval.Success);
            Assert.Contains("disabled", eval.Output);

            Assert.True(sqlite.GetConsoleHistory(10).Count >= 5);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
