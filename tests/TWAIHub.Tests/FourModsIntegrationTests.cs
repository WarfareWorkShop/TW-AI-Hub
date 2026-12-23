using TWAIHub.Adapters;
using TWAIHub.Contracts;
using TWAIHub.Core;
using Xunit;

namespace TWAIHub.Tests;

// End-to-end integration tests verifying all 4 evaluated mod feature areas:
// 1. JosipTheorem/total-war-attila-llm-ai (MIT): live spatial ASCII map injection + auto-created/replanned SQLite plans.
// 2. rfuzzo/TWASE (MIT): Attila TWASE detection + idempotent JSONL envelope writer & ACK reader.
// 3. Clean-room Living Diplomacy equivalent: promise expiry, ES/EN & declare_war breach detection, proactive inbox & mark-read.
// 4. Clean-room ConsulScriptum equivalent: SafeCampaignConsole extensions, strict token sanitization, Lua eval blocking & SQLite history.
public sealed class FourModsIntegrationTests
{
    private sealed class CapturingProvider(string responseText) : IAIProvider
    {
        public string Id => "fake-local";
        public EnvironmentKind Environment => EnvironmentKind.Local;
        public string? LastUserPrompt { get; private set; }
        public string? LastSystemPrompt { get; private set; }

        public Task<ProviderHealth> CheckHealthAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new ProviderHealth(true, null));

        public Task<IReadOnlyList<Model>> GetModelsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Model>>([]);

        public Task<Response> GenerateAsync(Generation request, CancellationToken cancellationToken)
        {
            LastUserPrompt = request.Input;
            LastSystemPrompt = request.SystemPrompt;
            return Task.FromResult(new Response(responseText, new Usage(100, 40, null, null), request.ModelId));
        }

        public async IAsyncEnumerable<Chunk> StreamAsync(Generation request, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.CompletedTask;
            yield return new Chunk(responseText);
        }
    }

    [Fact]
    public async Task Mod1OrchestratorInjectsSpatialAsciiMapAndAutoManagesStrategicPlans()
    {
        if (!SqliteMemoryStore.IsAvailable())
        {
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), $"twaihub-mod1-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            using var sqlite = new SqliteMemoryStore(Path.Combine(dir, "m1.db"));
            var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, sqlite);
            var provider = new CapturingProvider("{\"reply\":\"Holding frontier.\",\"action\":\"none\",\"arguments\":{}}");

            var request = new BridgeRequest(
                BridgeProtocol.CurrentVersion,
                "m1-evt-1",
                GameId.Rome2,
                "camp-m1",
                Turn: 2,
                IsMultiplayer: false,
                BridgeRequestKind.Diplomacy,
                "3c_palmyra",
                "3c_sassanid",
                "Estado de la frontera?",
                ContextSummary: "regions=4; treasury=3500",
                SpatialSummary: null,
                AllowedActions: ["none", "propose_trade", "declare_war"],
                MaxOutputTokens: 256,
                Language: ContentLanguage.Es);

            var resp = await orchestrator.HandleAsync(request, provider, "test-model", false, CancellationToken.None);
            Assert.Equal(BridgeStatus.Ok, resp.Status);
            Assert.NotNull(provider.LastUserPrompt);
            Assert.Contains("[Mapa ASCII 14x6", provider.LastUserPrompt);
            Assert.Contains("Ocultos por niebla: 1", provider.LastUserPrompt);

            var savedPlan = sqlite.GetStrategicPlan(GameId.Rome2, "camp-m1", "3c_sassanid");
            Assert.NotNull(savedPlan);
            Assert.False(savedPlan!.NeedsReplan);

            // Urgent Spanish war declaration must trigger replanning immediately.
            var warReq = request with { MessageId = "m1-evt-2", Turn = 3, ContextSummary = "Guerra declarada en Mesopotamia" };
            await orchestrator.HandleAsync(warReq, provider, "test-model", false, CancellationToken.None);

            var replanned = sqlite.GetStrategicPlan(GameId.Rome2, "camp-m1", "3c_sassanid");
            Assert.NotNull(replanned);
            Assert.True(replanned!.NeedsReplan);
            Assert.Contains("Guerra declarada", replanned.ReplanReason);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Mod2AttilaTwaseCommandWriterDetectsWritesIdempotentlyAndReadsAcks()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"twaihub-mod2-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(dir, "Attila.exe"), string.Empty);
            await File.WriteAllTextAsync(Path.Combine(dir, "twase.dll"), string.Empty);

            var writer = new AttilaTwaseCommandWriter(dir);
            var detect = writer.InspectInstallation();
            Assert.True(detect.AttilaFound);
            Assert.True(detect.TwaseInstalled);
            Assert.Contains("twase.dll", detect.TwaseArtifactPath);

            var req = new BridgeRequest(
                BridgeProtocol.CurrentVersion, "att-1", GameId.Attila, "att-c1", 4, false,
                BridgeRequestKind.Diplomacy, "att_fact_western_roman_empire", "att_fact_visigoths",
                "Offer foederati land", null, null, ["none", "propose_peace"], 200, ContentLanguage.En);
            var resp = new BridgeResponse(
                BridgeProtocol.CurrentVersion, "att-1", GameId.Attila, BridgeStatus.Ok, null,
                "Agreed.", "propose_peace", "{}", "abc", "ollama", "m", 10, 5);

            Assert.True(await writer.AppendEnvelopeAsync(req, resp));
            // Second write with same MessageId must be ignored (idempotent).
            Assert.False(await writer.AppendEnvelopeAsync(req, resp));

            var lines = await File.ReadAllLinesAsync(writer.CommandsPath);
            Assert.Single(lines);
            Assert.Contains("\"actionType\":\"propose_peace\"", lines[0]);

            await File.WriteAllTextAsync(writer.AcksPath, "ACK|att-1|OK|Executed\n");
            var acks = writer.ReadAcks();
            Assert.Single(acks);
            Assert.Equal("att-1", acks[0].MessageId);
            Assert.Equal("OK", acks[0].Status);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Mod3PromisesExpireAutomaticallyBreakOnSpanishOrActionAndUpdateInboxRead()
    {
        if (!SqliteMemoryStore.IsAvailable())
        {
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), $"twaihub-mod3-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            using var sqlite = new SqliteMemoryStore(Path.Combine(dir, "m3.db"));
            var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, sqlite);

            sqlite.SavePromise(new DiplomaticPromise(
                "p-exp", GameId.Rome2, "camp-m3", "rom_rome", "rom_carthage",
                PromiseKind.Trade, 1, 3, PromiseStatus.Active, "Grain trade pact", DateTimeOffset.UtcNow));
            sqlite.SavePromise(new DiplomaticPromise(
                "p-brk", GameId.Rome2, "camp-m3", "rom_rome", "rom_carthage",
                PromiseKind.Peace, 1, 10, PromiseStatus.Active, "Peace treaty", DateTimeOffset.UtcNow));

            var warProvider = new CapturingProvider("{\"reply\":\"Then war it is!\",\"action\":\"declare_war\",\"arguments\":{}}");
            var req = new BridgeRequest(
                BridgeProtocol.CurrentVersion, "m3-1", GameId.Rome2, "camp-m3", 4, false,
                BridgeRequestKind.Diplomacy, "rom_rome", "rom_carthage", "No truce.",
                ContextSummary: null, SpatialSummary: null,
                AllowedActions: ["none", "declare_war"], MaxOutputTokens: 200, Language: ContentLanguage.Es);

            var resp = await orchestrator.HandleAsync(req, warProvider, "m", false, CancellationToken.None);
            Assert.Equal("declare_war", resp.ProposedAction);

            var allPromises = sqlite.GetPromises(GameId.Rome2, "camp-m3");
            Assert.Equal(PromiseStatus.Fulfilled, allPromises.Single(p => p.Id == "p-exp").Status);
            Assert.Equal(PromiseStatus.Broken, allPromises.Single(p => p.Id == "p-brk").Status);

            var inbox = sqlite.GetInboxMessages(GameId.Rome2, "camp-m3");
            var dispatch = Assert.Single(inbox);
            Assert.Equal(InboxMessageKind.Warning, dispatch.Kind);
            Assert.Equal(InboxStatus.Unread, dispatch.Status);

            sqlite.UpdateInboxStatus(dispatch.Id, InboxStatus.Read);
            Assert.Equal(InboxStatus.Read, sqlite.GetInboxMessages(GameId.Rome2, "camp-m3").Single().Status);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Mod4SafeCampaignConsoleSupportsPlanReviewReadSoulHistoryAndBlocksInjection()
    {
        if (!SqliteMemoryStore.IsAvailable())
        {
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), $"twaihub-mod4-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            using var sqlite = new SqliteMemoryStore(Path.Combine(dir, "m4.db"));
            var writer = new Rome2CommandWriter(dir);
            var console = new SafeCampaignConsole(sqlite, writer);

            // Unsafe directives and injection tokens must be rejected outright.
            Assert.False((await console.ExecuteAsync("loadstring('os.exit()')", GameId.Rome2, "c4", ContentLanguage.En)).Success);
            Assert.False((await console.ExecuteAsync("dofile evil.lua", GameId.Rome2, "c4", ContentLanguage.Es)).Success);
            Assert.False((await console.ExecuteAsync("war rom_rome rom|bad;inject", GameId.Rome2, "c4", ContentLanguage.En)).Success);

            // Valid plan + review lifecycle.
            var initial = await console.ExecuteAsync("plan rom_rome", GameId.Rome2, "c4", ContentLanguage.Es);
            Assert.True(initial.Success);
            var reviewed = await console.ExecuteAsync("plan review rom_rome Expansiva Tomar Capua", GameId.Rome2, "c4", ContentLanguage.Es);
            Assert.True(reviewed.Success);
            Assert.Contains("Tomar Capua", reviewed.Output);

            // Soul viewer command works cleanly.
            var soul = await console.ExecuteAsync("soul r2_gaul_caesar", GameId.Rome2, "c4", ContentLanguage.Es);
            Assert.True(soul.Success);
            Assert.Contains("Clementia et Celeritas", soul.Output);

            // Promise + war breaks promise and queues safe Rome II command.
            Assert.True((await console.ExecuteAsync("promise rom_rome rom_carthage Peace 5 Truce", GameId.Rome2, "c4", ContentLanguage.En)).Success);
            var warRes = await console.ExecuteAsync("war rom_rome rom_carthage", GameId.Rome2, "c4", ContentLanguage.En);
            Assert.True(warRes.Success);
            Assert.Contains("Broken promises: 1", warRes.Output);
            Assert.True(File.Exists(writer.CommandsPath));

            // Inbox read command updates SQLite status.
            sqlite.SaveInboxMessage(new FactionInboxMessage(
                "inb-1", GameId.Rome2, "c4", "rom_carthage", "rom_rome", 1,
                InboxMessageKind.Letter, "Sub", "Body", InboxStatus.Unread, DateTimeOffset.UtcNow));
            Assert.True((await console.ExecuteAsync("read inb-1", GameId.Rome2, "c4", ContentLanguage.Es)).Success);
            Assert.Equal(InboxStatus.Read, sqlite.GetInboxMessages(GameId.Rome2, "c4").Single().Status);

            // History command reads persisted console log.
            var hist = await console.ExecuteAsync("history 10", GameId.Rome2, "c4", ContentLanguage.En);
            Assert.True(hist.Success);
            Assert.Contains("loadstring", hist.Output);
            Assert.Contains("ERR", hist.Output);
            Assert.Contains("OK", hist.Output);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}
