using TWAIHub.Adapters;
using TWAIHub.Contracts;
using TWAIHub.Core;
using TWAIHub.Providers;
using Xunit;

namespace TWAIHub.Tests;

public sealed class PersistenceAndSecurityTests
{
    [Fact]
    public void SqliteMemoryStorePersistsAccentedUtf8MemoriesAuditAndTokenUsage()
    {
        if (!SqliteMemoryStore.IsAvailable())
        {
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), $"twaihub-sql-campaña-{Guid.NewGuid():N}");
        var dbPath = Path.Combine(dir, "memoria.db");
        var now = new DateTimeOffset(2026, 12, 22, 19, 0, 0, TimeSpan.Zero);

        try
        {
            using (var store = new SqliteMemoryStore(dbPath, maxEntriesPerFaction: 2))
            {
                store.Record(new FactionMemoryEntry("camp-ñ", GameId.Warhammer3, "dwf", 1, "Juramento inicial", now));
                store.Record(new FactionMemoryEntry("camp-ñ", GameId.Warhammer3, "dwf", 2, "Pacto de ámbar firmado", now.AddMinutes(1)));
                store.Record(new FactionMemoryEntry("camp-ñ", GameId.Warhammer3, "dwf", 3, "Alianza sellada en Karaz-a-Karak", now.AddMinutes(2)));

                store.RecordAudit(new AuditEntry(
                    "aud-1", now, GameId.Warhammer3, "camp-ñ", "dwf", "Diplomacy", "Ok", null, "ollama", "llama3.1",
                    120, 40, "Prueba con clave sk-1234567890abcdef oculta"));
                store.RecordAudit(new AuditEntry(
                    "aud-2", now.AddMinutes(1), GameId.Warhammer3, "camp-ñ", "dwf", "Diplomacy", "Ok", null, "ollama", "llama3.1",
                    null, null, "Sin métricas"));
            }

            using (var reopened = new SqliteMemoryStore(dbPath, maxEntriesPerFaction: 2))
            {
                var recent = reopened.GetRecent(GameId.Warhammer3, "camp-ñ", "dwf");
                Assert.Equal(2, recent.Count);
                Assert.Equal(2, recent[0].Turn);
                Assert.Contains("ámbar", recent[0].Summary);
                Assert.Equal(3, recent[1].Turn);

                var audit = reopened.GetRecentAudit(10);
                Assert.Equal(2, audit.Count);
                Assert.DoesNotContain("sk-1234567890abcdef", audit.First(a => a.Id == "aud-1").Summary);
                Assert.Contains("[REDACTED]", audit.First(a => a.Id == "aud-1").Summary);

                var usage = reopened.GetCampaignTokenUsage(GameId.Warhammer3, "camp-ñ");
                Assert.Equal(120, usage.KnownInputTokens);
                Assert.Equal(40, usage.KnownOutputTokens);
                Assert.Equal(1, usage.CallsWithUnknownUsage);
                Assert.Equal(2, usage.TotalCalls);
            }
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
    public void TokenBudgetTrackerEnforcesPerTurnAndCampaignCaps()
    {
        var tracker = new TokenBudgetTracker(new TokenBudgetPolicy(MaxTotalTokensPerCampaign: 100, MaxOutputTokensPerTurn: 60));
        Assert.True(tracker.CanExecute(GameId.Rome2, "c1", 50));
        Assert.False(tracker.CanExecute(GameId.Rome2, "c1", 70));

        tracker.Record(GameId.Rome2, "c1", 40, 20);
        Assert.False(tracker.CanExecute(GameId.Rome2, "c1", 50));
        Assert.True(tracker.CanExecute(GameId.Rome2, "c1", 40));

        tracker.Record(GameId.Rome2, "c1", null, null);
        var summary = tracker.GetSummary(GameId.Rome2, "c1");
        Assert.Equal(60, summary.TotalKnownTokens);
        Assert.Equal(1, summary.CallsWithUnknownUsage);
        Assert.Equal(2, summary.TotalCalls);
    }

    [Fact]
    public async Task FactionPersonaRegistrySupportsBilingualBuiltInsAndPersistence()
    {
        var registry = new FactionPersonaRegistry();
        Assert.Contains("Dwarfen", registry.GetPrompt("wh3_karaz_a_karak", ContentLanguage.En));
        Assert.Contains("enana", registry.GetPrompt("wh3_karaz_a_karak", ContentLanguage.Es));

        var temp = Path.Combine(Path.GetTempPath(), $"twaihub-personas-{Guid.NewGuid():N}.json");
        try
        {
            registry.Register(new FactionPersona("custom_test", GameId.Attila, "Rey godo", "Gothic King", "Habla como godo.", "Speak as a Gothic king."));
            await registry.SaveToFileAsync(temp);

            var reloaded = new FactionPersonaRegistry();
            await reloaded.LoadFromFileAsync(temp);
            Assert.Equal("Speak as a Gothic king.", reloaded.GetPrompt("custom_test", ContentLanguage.En));
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    [Fact]
    public void CompositeApiKeyStoreFallsBackToSecondaryStore()
    {
        var primary = new InMemoryApiKeyStore();
        var secondary = new InMemoryApiKeyStore();
        secondary.SetKey("openai", "sk-secondary-12345");

        var composite = new CompositeApiKeyStore(primary, secondary);
        Assert.Equal("sk-secondary-12345", composite.GetKey("openai"));

        primary.SetKey("openai", "sk-primary-67890");
        Assert.Equal("sk-primary-67890", composite.GetKey("openai"));
    }

    [Fact]
    public void WindowsCredentialStoreRoundTripsAndDeletesTempEntry()
    {
        if (!WindowsCredentialStore.IsSupported)
        {
            return;
        }

        var prefix = $"TWAIHub.Test.{Guid.NewGuid():N}/";
        var store = new WindowsCredentialStore(prefix);
        const string provider = "testprov";
        try
        {
            Assert.Null(store.GetKey(provider));
            store.SetKey(provider, "fake-test-secret-value-not-real");
            Assert.Equal("fake-test-secret-value-not-real", store.GetKey(provider));
            Assert.True(store.DeleteKey(provider));
            Assert.Null(store.GetKey(provider));
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Sandboxed environments may deny Credential Manager persistence; safe to skip only on explicit Win32 denial.
        }
        finally
        {
            _ = store.DeleteKey(provider);
        }
    }

    [Fact]
    public async Task ModStagingExporterExportsVerifiesAndDetectsTampering()
    {
        var root = Path.Combine(Path.GetTempPath(), $"twaihub-stage-{Guid.NewGuid():N}");
        var src = Path.Combine(root, "src");
        var outDir = Path.Combine(root, "out");
        Directory.CreateDirectory(src);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(src, "twai_test.lua"), "out('[TWAI_WH3] ok')");
            await File.WriteAllTextAsync(Path.Combine(src, "README.md"), "# Test");

            var manifest = await ModStagingExporter.ExportAsync(GameId.Warhammer3, src, outDir);
            Assert.Equal(2, manifest.Files.Count);
            Assert.True(await ModStagingExporter.VerifyManifestAsync(outDir));

            // Tamper with staged Lua file and ensure SHA-256 verification catches it.
            var stagedLua = Path.Combine(outDir, "data", "script", "campaign", "mod", "twai_test.lua");
            await File.WriteAllTextAsync(stagedLua, "out('tampered')");
            Assert.False(await ModStagingExporter.VerifyManifestAsync(outDir));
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
