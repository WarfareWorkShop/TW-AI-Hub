using System.Runtime.CompilerServices;
using System.Text;
using TWAIHub.Adapters;
using TWAIHub.Contracts;
using TWAIHub.Core;
using Xunit;

namespace TWAIHub.Tests;

public sealed class Rome2IntegrationTests
{
    private sealed class FakeRome2Provider : IAIProvider
    {
        public string Id => "ollama";
        public EnvironmentKind Environment => EnvironmentKind.Local;
        public Task<ProviderHealth> CheckHealthAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new ProviderHealth(true, null));
        public Task<IReadOnlyList<Model>> GetModelsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Model>>([]);
        public Task<Response> GenerateAsync(Generation request, CancellationToken cancellationToken) =>
            Task.FromResult(new Response(
                "{\"reply\":\"El Senado recuerda la amenaza de Cartago.\",\"action\":\"propose_trade\",\"arguments\":{}}",
                new Usage(42, 18, null, null),
                request.ModelId));
        public async IAsyncEnumerable<Chunk> StreamAsync(Generation request, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.Yield();
            yield return new Chunk("ok");
        }
    }

    [Fact]
    public void Pfh4PackFileReadsRealRome2PacksWhenConfigured()
    {
        var dataDir = Environment.GetEnvironmentVariable("TWAIHUB_ROME2_DATA");
        if (string.IsNullOrWhiteSpace(dataDir))
        {
            return;
        }

        var bootPack = Path.Combine(dataDir, "boot.pack");
        var invasionPack = Path.Combine(dataDir, "invasion.pack");
        if (!File.Exists(bootPack) || !File.Exists(invasionPack))
        {
            return;
        }

        var (bootHeader, bootEntries) = Pfh4PackFile.ReadIndex(bootPack);
        Assert.Equal("PFH4", bootHeader.Magic);
        Assert.True(bootHeader.HasEntryTimestamps);
        Assert.Equal(12, bootEntries.Count);

        var (invHeader, invEntries) = Pfh4PackFile.ReadIndex(invasionPack);
        Assert.Equal("PFH4", invHeader.Magic);
        Assert.False(invHeader.HasEntryTimestamps);
        Assert.Equal(Pfh4PackType.Release, invHeader.PackType);
        Assert.Equal(21, invEntries.Count);
    }

    [Fact]
    public void Rome2ModInstallerBuildsInstallsAndRestoresInIsolatedDirs()
    {
        var root = Path.Combine(Path.GetTempPath(), $"twaihub-r2-{Guid.NewGuid():N}");
        var templates = Path.Combine(root, "templates");
        var dataDir = Path.Combine(root, "data");
        var scriptsDir = Path.Combine(root, "scripts");
        var backupDir = Path.Combine(root, "backup");
        var packPath = Path.Combine(root, "twai_rome2.pack");
        Directory.CreateDirectory(templates);
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(scriptsDir);

        try
        {
            File.WriteAllText(Path.Combine(templates, "all_scripted.lua"), "-- all_scripted hook\n");
            File.WriteAllText(Path.Combine(templates, "campaign_script_header.lua"), "-- header hook\nout.ting('ok')");
            File.WriteAllText(Path.Combine(templates, "twai_rome2_bridge.lua"), "-- bridge\nfunction twai_rome2_init() end");

            Rome2ModInstaller.BuildPack(templates, packPath);
            var (header, entries) = Pfh4PackFile.ReadIndex(packPath);
            Assert.Equal(Pfh4PackType.Mod, header.PackType);
            Assert.Equal(2, entries.Count);
            Assert.Contains(entries, e => e.Path == @"lua_scripts\all_scripted.lua");
            Assert.Contains(entries, e => e.Path == @"lua_scripts\twai_rome2_bridge.lua");
            Assert.DoesNotContain(entries, e => e.Path == @"lua_scripts\campaign_script_header.lua");

            var extracted = Encoding.UTF8.GetString(Pfh4PackFile.ReadEntryBytes(packPath, @"lua_scripts\twai_rome2_bridge.lua")!);
            Assert.Contains("twai_rome2_init", extracted);

            // Prepare existing UTF-16 LE user.script.txt and verify exact byte-for-byte restore.
            var userScript = Path.Combine(scriptsDir, "user.script.txt");
            var originalBytes = new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes("mod \"existing.pack\";\r\n")).ToArray();
            File.WriteAllBytes(userScript, originalBytes);

            var manifest = Rome2ModInstaller.Install(packPath, dataDir, scriptsDir, backupDir, checkRunningProcess: false);
            Assert.True(File.Exists(Path.Combine(dataDir, Rome2ModInstaller.PackFileName)));
            var modifiedText = Encoding.Unicode.GetString(File.ReadAllBytes(userScript), 2, File.ReadAllBytes(userScript).Length - 2);
            Assert.Contains("existing.pack", modifiedText);
            Assert.Contains("twai_rome2.pack", modifiedText);
            Assert.Equal(64, manifest.InstalledPackSha256.Length);

            Assert.True(Rome2ModInstaller.Uninstall(backupDir, checkRunningProcess: false));
            Assert.False(File.Exists(Path.Combine(dataDir, Rome2ModInstaller.PackFileName)));
            Assert.Equal(originalBytes, File.ReadAllBytes(userScript));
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
    public async Task Rome2EventLogEndToEndFlowsThroughTailerMailboxOrchestratorAndSqlite()
    {
        if (!SqliteMemoryStore.IsAvailable())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), $"twaihub-r2-e2e-{Guid.NewGuid():N}");
        var logFile = Path.Combine(root, "twai_rome2_events.log");
        var mailboxDir = Path.Combine(root, "mailbox");
        var dbPath = Path.Combine(root, "rome2.db");
        Directory.CreateDirectory(root);

        try
        {
            await File.WriteAllTextAsync(logFile,
                "[TWAI_ROME2] BRIDGE_READY\n" +
                "[TWAI_ROME2] {\"protocolVersion\":\"1.0\",\"messageId\":\"r2-t3-1\",\"game\":\"Rome2\",\"campaignId\":\"rome2-main_rome\",\"turn\":3,\"isMultiplayer\":false,\"kind\":\"Diplomacy\",\"playerFaction\":\"rom_rome\",\"targetFaction\":\"rom_carthage\",\"contextSummary\":\"Positive diplomatic event\",\"allowedActions\":[\"none\",\"propose_trade\",\"propose_peace\"]}\n");

            var tailer = new ScriptLogTailer(logFile, startAtEnd: false);
            var markers = tailer.ReadNewMarkers(ContentLanguage.Es);
            var marker = Assert.Single(markers);
            Assert.Equal(GameId.Rome2, marker.Game);
            Assert.Equal("rom_carthage", marker.Request.TargetFaction);

            var bridge = new FileMailboxBridge(mailboxDir);
            await bridge.EnqueueRequestAsync(marker.Request);

            using var sqlite = new SqliteMemoryStore(dbPath);
            var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, sqlite);
            var provider = new FakeRome2Provider();

            var handled = await bridge.ProcessPendingAsync(
                (req, ct) => orchestrator.HandleAsync(req, provider, "test-model", false, ct));
            Assert.Equal(1, handled);

            var resp = await bridge.ReadResponseAsync("r2-t3-1");
            Assert.NotNull(resp);
            Assert.Equal(BridgeStatus.Ok, resp!.Status);
            Assert.Equal("propose_trade", resp.ProposedAction);
            Assert.Contains("Cartago", resp.ReplyText);
            Assert.Single(sqlite.GetRecent(GameId.Rome2, "rome2-main_rome", "rom_carthage"));
            Assert.Single(sqlite.GetRecentAudit(10));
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
    public async Task Rome2CommandWriterSanitizesValidatesGiftBoundsAndParsesAcks()
    {
        var root = Path.Combine(Path.GetTempPath(), $"twaihub-r2-cmd-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var writer = new Rome2CommandWriter(root);
            var req = new BridgeRequest(
                "1.0", "r2-t2-9", GameId.Rome2, "rome2-empire_divided", 2, false,
                BridgeRequestKind.Diplomacy, "3c_palmyra", "3c_rome", "Propuesta");

            // Disallowed action downgraded to none; pipe & newline sanitized.
            var badResp = new BridgeResponse(
                "1.0", "r2-t2-9", GameId.Rome2, BridgeStatus.Ok, null,
                "Salve|Roma\nPaz", "propose_region_trade", "{}", null, "ollama", "m", 1, 1);
            await writer.AppendResponseCommandAsync(req, badResp);

            // Gift amount clamped to safe maximum 50000.
            var giftResp = new BridgeResponse(
                "1.0", "r2-t2-9", GameId.Rome2, BridgeStatus.Ok, null,
                "Aceptad oro", "send_gift", "{\"amount\":999999}", null, "ollama", "m", 1, 1);
            await writer.AppendResponseCommandAsync(req, giftResp);

            var lines = await File.ReadAllLinesAsync(writer.CommandsPath);
            Assert.Equal(2, lines.Length);
            Assert.Equal("ACTION|r2-t2-9|none|3c_palmyra|3c_rome|0|Salve/Roma Paz", lines[0]);
            Assert.Equal("ACTION|r2-t2-9|send_gift|3c_palmyra|3c_rome|50000|Aceptad oro", lines[1]);

            await File.WriteAllTextAsync(writer.AcksPath, "ACK|r2-t2-9|EXECUTED|send_gift 3c_palmyra->3c_rome\n");
            var ack = Assert.Single(writer.ReadAcks());
            Assert.Equal("r2-t2-9", ack.MessageId);
            Assert.Equal("EXECUTED", ack.Status);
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
