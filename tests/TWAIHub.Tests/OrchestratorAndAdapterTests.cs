using System.Runtime.CompilerServices;
using TWAIHub.Adapters;
using TWAIHub.Contracts;
using TWAIHub.Core;
using Xunit;

namespace TWAIHub.Tests;

public sealed class OrchestratorAndAdapterTests
{
    private sealed class FakeProvider(string id, EnvironmentKind env, string outputText) : IAIProvider
    {
        public string Id { get; } = id;
        public EnvironmentKind Environment { get; } = env;
        public Generation? LastGeneration { get; private set; }

        public Task<ProviderHealth> CheckHealthAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new ProviderHealth(true, null));

        public Task<IReadOnlyList<Model>> GetModelsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Model>>([new Model(Id, "fake-model", Environment, Capability.Streaming, 8192, true)]);

        public Task<Response> GenerateAsync(Generation request, CancellationToken cancellationToken)
        {
            LastGeneration = request;
            return Task.FromResult(new Response(outputText, new Usage(50, 20, null, null), request.ModelId));
        }

        public async IAsyncEnumerable<Chunk> StreamAsync(
            Generation request,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.Yield();
            yield return new Chunk(outputText, new Usage(50, 20, null, null));
        }
    }

    private static BridgeRequest MakeRequest(
        GameId game,
        bool isMultiplayer = false,
        IReadOnlyList<string>? allowedActions = null,
        string version = BridgeProtocol.CurrentVersion) =>
        new(
            version,
            $"msg-{Guid.NewGuid():N}",
            game,
            "camp-01",
            10,
            isMultiplayer,
            BridgeRequestKind.Diplomacy,
            "player_fac",
            "target_fac",
            "Proponemos comercio.",
            "Relación neutral.",
            null,
            allowedActions ?? ["none", "propose_trade", "propose_region_trade"],
            300);

    [Fact]
    public async Task RejectsMultiplayerAndUnauthorizedCloudCalls()
    {
        var memory = new CampaignMemoryStore();
        var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, memory);
        var local = new FakeProvider("ollama", EnvironmentKind.Local, "{\"reply\":\"ok\",\"action\":\"none\",\"arguments\":{}}");
        var cloud = new FakeProvider("openai", EnvironmentKind.Cloud, "{\"reply\":\"ok\",\"action\":\"none\",\"arguments\":{}}");

        var mp = await orchestrator.HandleAsync(MakeRequest(GameId.Warhammer3, isMultiplayer: true), local, "fake", false, CancellationToken.None);
        Assert.Equal(BridgeStatus.Rejected, mp.Status);
        Assert.Equal("MULTIPLAYER_DISABLED", mp.ErrorCode);

        var denied = await orchestrator.HandleAsync(MakeRequest(GameId.Warhammer3), cloud, "fake", allowCloudTransmission: false, CancellationToken.None);
        Assert.Equal(BridgeStatus.Rejected, denied.Status);
        Assert.Equal("CLOUD_TRANSMISSION_DENIED", denied.ErrorCode);

        var badVer = await orchestrator.HandleAsync(MakeRequest(GameId.Warhammer3, version: "9.9"), local, "fake", false, CancellationToken.None);
        Assert.Equal(BridgeStatus.Rejected, badVer.Status);
        Assert.Equal("UNSUPPORTED_PROTOCOL", badVer.ErrorCode);
    }

    [Fact]
    public async Task Warhammer3AcceptsAllowedActionAndRecordsMemory()
    {
        var memory = new CampaignMemoryStore();
        var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, memory);
        var provider = new FakeProvider("ollama", EnvironmentKind.Local,
            "{\"reply\":\"Aceptamos el comercio.\",\"action\":\"propose_trade\",\"arguments\":{\"turns\":10}}");

        var res = await orchestrator.HandleAsync(MakeRequest(GameId.Warhammer3), provider, "llama3.1", false, CancellationToken.None);
        Assert.Equal(BridgeStatus.Ok, res.Status);
        Assert.Equal("propose_trade", res.ProposedAction);
        Assert.True(ProposalIntegrity.Verify(res.ProposedActionArgumentsJson, res.ProposedActionDigest!));
        Assert.Single(memory.GetRecent(GameId.Warhammer3, "camp-01", "target_fac"));
    }

    [Fact]
    public async Task Rome2DowngradesUnsupportedWh3ActionToNone()
    {
        var memory = new CampaignMemoryStore();
        var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, memory);
        var provider = new FakeProvider("ollama", EnvironmentKind.Local,
            "{\"reply\":\"Cedemos la región.\",\"action\":\"propose_region_trade\",\"arguments\":{\"region\":\"latium\"}}");

        var res = await orchestrator.HandleAsync(MakeRequest(GameId.Rome2), provider, "llama3.1", false, CancellationToken.None);
        Assert.Equal(BridgeStatus.Ok, res.Status);
        Assert.Equal(BridgeProtocol.NoAction, res.ProposedAction);
        Assert.Equal("{}", res.ProposedActionArgumentsJson);
    }

    [Fact]
    public async Task Shogun2EnforcesNarrativeOnlyMode()
    {
        var memory = new CampaignMemoryStore();
        var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, memory);
        var provider = new FakeProvider("ollama", EnvironmentKind.Local,
            "{\"reply\":\"El shogunato observa vuestras naves.\",\"action\":\"propose_trade\",\"arguments\":{}}");

        var res = await orchestrator.HandleAsync(MakeRequest(GameId.Shogun2), provider, "llama3.1", false, CancellationToken.None);
        Assert.Equal(BridgeStatus.Ok, res.Status);
        Assert.Equal(BridgeProtocol.NoAction, res.ProposedAction);
        Assert.Contains("shogunato", res.ReplyText);
    }

    [Fact]
    public void ParseReplyFallsBackSafelyForPlainText()
    {
        var parsed = DiplomacyOrchestrator.ParseReply("Respuesta libre sin JSON");
        Assert.Equal("Respuesta libre sin JSON", parsed.Reply);
        Assert.Equal(BridgeProtocol.NoAction, parsed.Action);
        Assert.Equal("{}", parsed.ArgumentsJson);
    }

    [Fact]
    public async Task BilingualPromptsAndRejectionsSupportSpanishAndEnglish()
    {
        var memory = new CampaignMemoryStore();
        var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, memory);
        var local = new FakeProvider("ollama", EnvironmentKind.Local, "{\"reply\":\"Understood.\",\"action\":\"none\",\"arguments\":{}}");

        var enReq = MakeRequest(GameId.Warhammer3) with { Language = ContentLanguage.En, PlayerMessage = "We seek trade." };
        var enRes = await orchestrator.HandleAsync(enReq, local, "llama3.1", false, CancellationToken.None);
        Assert.Equal(BridgeStatus.Ok, enRes.Status);
        Assert.Contains("Reply in English.", local.LastGeneration!.SystemPrompt);
        Assert.Contains("Player message:", local.LastGeneration.Input);
        Assert.Contains("Reply (none)", memory.GetRecent(GameId.Warhammer3, "camp-01", "target_fac").Single().Summary);

        var enMp = await orchestrator.HandleAsync(enReq with { IsMultiplayer = true }, local, "llama3.1", false, CancellationToken.None);
        Assert.Equal("MULTIPLAYER_DISABLED", enMp.ErrorCode);
        Assert.Contains("multiplayer campaigns", enMp.ReplyText);

        var esReq = MakeRequest(GameId.Warhammer3) with { Language = ContentLanguage.Es, PlayerMessage = "Buscamos comercio." };
        var esRes = await orchestrator.HandleAsync(esReq, local, "llama3.1", false, CancellationToken.None);
        Assert.Equal(BridgeStatus.Ok, esRes.Status);
        Assert.Contains("Responde en español.", local.LastGeneration!.SystemPrompt);
        Assert.Contains("Mensaje del jugador:", local.LastGeneration.Input);

        var esMp = await orchestrator.HandleAsync(esReq with { IsMultiplayer = true }, local, "llama3.1", false, CancellationToken.None);
        Assert.Contains("campañas multijugador", esMp.ReplyText);

        Assert.Equal(ContentLanguage.En, LanguageHelper.ParseOrDefault("en-US"));
        Assert.Equal(ContentLanguage.Es, LanguageHelper.ParseOrDefault("es-ES"));
        Assert.Equal(ContentLanguage.Es, LanguageHelper.ParseOrDefault(null));
    }

    private sealed class TimeoutProvider : IAIProvider
    {
        public string Id => "lmstudio";
        public EnvironmentKind Environment => EnvironmentKind.Local;
        public Task<ProviderHealth> CheckHealthAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new ProviderHealth(true, null));
        public Task<IReadOnlyList<Model>> GetModelsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Model>>([]);
        public Task<Response> GenerateAsync(Generation request, CancellationToken cancellationToken) =>
            throw new TaskCanceledException("Simulated HttpClient timeout.");
        public async IAsyncEnumerable<Chunk> StreamAsync(Generation request, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.Yield();
            yield break;
        }
    }

    [Fact]
    public async Task OrchestratorConvertsProviderTimeoutToErrorResponseWithoutCrashing()
    {
        var memory = new CampaignMemoryStore();
        var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, memory);
        var req = MakeRequest(GameId.Rome2) with { Language = ContentLanguage.En };

        var resp = await orchestrator.HandleAsync(req, new TimeoutProvider(), "local-test-model", false, CancellationToken.None);
        Assert.Equal(BridgeStatus.Error, resp.Status);
        Assert.Equal("TIMEOUT", resp.ErrorCode);
        Assert.Contains("timed out", resp.ReplyText);
    }

    [Fact]
    public async Task OrchestratorEnforcesTokenBudgetAndAuditsToSqlite()
    {
        if (!SqliteMemoryStore.IsAvailable())
        {
            return;
        }

        var dbPath = Path.Combine(Path.GetTempPath(), $"twaihub-orch-{Guid.NewGuid():N}.db");
        try
        {
            using var sqlite = new SqliteMemoryStore(dbPath);
            var budget = new TokenBudgetTracker(new TokenBudgetPolicy(MaxTotalTokensPerCampaign: 100, MaxOutputTokensPerTurn: 60));
            var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, sqlite, budgetTracker: budget);
            var provider = new FakeProvider("ollama", EnvironmentKind.Local,
                "{\"reply\":\"Acuerdo.\",\"action\":\"none\",\"arguments\":{}}");

            // First call: FakeProvider reports 50 in + 20 out = 70 total.
            var req1 = MakeRequest(GameId.Attila) with { MaxOutputTokens = 50 };
            var res1 = await orchestrator.HandleAsync(req1, provider, "llama3.1", false, CancellationToken.None);
            Assert.Equal(BridgeStatus.Ok, res1.Status);

            // Second call: 70 + 50 > 100 budget -> must be rejected cleanly.
            var req2 = MakeRequest(GameId.Attila) with { MaxOutputTokens = 50, Language = ContentLanguage.En };
            var res2 = await orchestrator.HandleAsync(req2, provider, "llama3.1", false, CancellationToken.None);
            Assert.Equal(BridgeStatus.Rejected, res2.Status);
            Assert.Equal("TOKEN_BUDGET_EXCEEDED", res2.ErrorCode);
            Assert.Contains("budget", res2.ReplyText, StringComparison.OrdinalIgnoreCase);

            var audit = sqlite.GetRecentAudit(10);
            Assert.Equal(2, audit.Count);
            Assert.Contains(audit, a => a.ErrorCode == "TOKEN_BUDGET_EXCEEDED");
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
    public async Task FileMailboxBridgeRoundTripsAndQuarantinesInvalidJson()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"twaihub-box-{Guid.NewGuid():N}");
        try
        {
            var bridge = new FileMailboxBridge(dir);
            var memory = new CampaignMemoryStore();
            var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, memory);
            var provider = new FakeProvider("ollama", EnvironmentKind.Local,
                "{\"reply\":\"Trato hecho.\",\"action\":\"propose_trade\",\"arguments\":{}}");

            var req = MakeRequest(GameId.Warhammer3);
            await bridge.EnqueueRequestAsync(req);

            var badPath = Path.Combine(bridge.InboxDirectory, "corrupt.request.json");
            await File.WriteAllTextAsync(badPath, "{ not valid json");

            var handled = await bridge.ProcessPendingAsync(
                (r, ct) => orchestrator.HandleAsync(r, provider, "llama3.1", false, ct));

            Assert.Equal(1, handled);
            var response = await bridge.ReadResponseAsync(req.MessageId);
            Assert.NotNull(response);
            Assert.Equal(BridgeStatus.Ok, response!.Status);
            Assert.Equal("propose_trade", response.ProposedAction);
            Assert.Single(Directory.GetFiles(bridge.ProcessedDirectory, "*.request.json"));
            Assert.Single(Directory.GetFiles(bridge.FailedDirectory, "*.request.json"));

            Assert.Throws<ArgumentException>(() => FileMailboxBridge.EnsureSafeId("../escape"));
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}
