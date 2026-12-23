using TWAIHub.Contracts;
using TWAIHub.Core;
using Xunit;

namespace TWAIHub.Tests;

public sealed class CoreTests
{
    private static readonly Model LocalModel = new(
        "ollama",
        "llama3.1",
        EnvironmentKind.Local,
        Capability.Streaming | Capability.StructuredOutput,
        8192,
        true);

    [Fact]
    public void OfflineLocalNeverFallsBackToCloud()
    {
        var cloud = LocalModel with { ProviderId = "openai", Environment = EnvironmentKind.Cloud };
        Model[] catalog = [LocalModel with { Available = false }, cloud];

        Assert.Empty(ModelRouter.Candidates(catalog, Capability.Streaming, 1024, EnvironmentKind.Local));
        Assert.Empty(ModelRouter.Candidates(catalog, Capability.Streaming, 1024, EnvironmentKind.Cloud, allowCloudTransmission: false));
        Assert.Equal(cloud, Assert.Single(ModelRouter.Candidates(catalog, Capability.Streaming, 1024, EnvironmentKind.Cloud, allowCloudTransmission: true)));
    }

    [Fact]
    public void RequiresKnownContextAndVerifiedCapabilities()
    {
        Model[] catalog = [LocalModel, LocalModel with { ContextTokens = null }, LocalModel with { Verified = Capability.None }];

        Assert.Equal(LocalModel, Assert.Single(ModelRouter.Candidates(catalog, LocalModel.Verified, 8192)));
        Assert.Empty(ModelRouter.Candidates(catalog, Capability.Streaming, 8193));
        Assert.Empty(ModelRouter.Candidates(catalog, Capability.Reasoning, 1));
    }

    [Fact]
    public void ProposalIntegrityComputesAndVerifiesExactSha256()
    {
        var digest = ProposalIntegrity.Fingerprint("{\"gold\":500}");
        Assert.Equal(64, digest.Sha256Hex.Length);
        Assert.True(ProposalIntegrity.Verify("{\"gold\":500}", digest.Sha256Hex));
        Assert.False(ProposalIntegrity.Verify("{\"gold\": 500}", digest.Sha256Hex));
    }

    [Fact]
    public void SecretRedactorMasksApiKeysAndBearerTokens()
    {
        const string input = "Failed auth with sk-1234567890abcdef and sk-ant-1234567890abcdef and AIzaSyA12345678901234567890 and Bearer tok_1234567890abcdef";
        var redacted = SecretRedactor.Redact(input);

        Assert.DoesNotContain("sk-1234567890abcdef", redacted);
        Assert.DoesNotContain("sk-ant-1234567890abcdef", redacted);
        Assert.DoesNotContain("AIzaSyA12345678901234567890", redacted);
        Assert.DoesNotContain("tok_1234567890abcdef", redacted);
        Assert.Contains("[REDACTED]", redacted);
    }

    [Fact]
    public async Task CampaignMemoryStoreCapsPerFactionAndPersists()
    {
        var store = new CampaignMemoryStore(maxEntriesPerFaction: 2);
        var now = new DateTimeOffset(2026, 12, 22, 18, 0, 0, TimeSpan.Zero);

        store.Record(new FactionMemoryEntry("c1", GameId.Warhammer3, "dwf", 1, "Saludo inicial", now));
        store.Record(new FactionMemoryEntry("c1", GameId.Warhammer3, "dwf", 2, "Pacto comercial", now.AddMinutes(1)));
        store.Record(new FactionMemoryEntry("c1", GameId.Warhammer3, "dwf", 3, "Tregua firmada", now.AddMinutes(2)));

        var recent = store.GetRecent(GameId.Warhammer3, "c1", "dwf");
        Assert.Equal(2, recent.Count);
        Assert.Equal(2, recent[0].Turn);
        Assert.Equal(3, recent[1].Turn);

        var tempFile = Path.Combine(Path.GetTempPath(), $"twaihub-mem-{Guid.NewGuid():N}.json");
        try
        {
            await store.SaveToFileAsync(tempFile);
            var reloaded = new CampaignMemoryStore(maxEntriesPerFaction: 2);
            await reloaded.LoadFromFileAsync(tempFile);
            Assert.Equal(2, reloaded.GetRecent(GameId.Warhammer3, "c1", "dwf").Count);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }
}
