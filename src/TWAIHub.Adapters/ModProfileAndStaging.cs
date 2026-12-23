using System.Text.Json;
using TWAIHub.Contracts;
using TWAIHub.Core;

namespace TWAIHub.Adapters;

public sealed class ModProfileManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly Dictionary<GameId, GameProfile> _profiles = [];

    public IReadOnlyCollection<GameProfile> All => _profiles.Values;

    public void Set(GameProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _profiles[profile.Game] = profile;
    }

    public GameProfile GetOrDefault(GameId game, ContentLanguage language = ContentLanguage.Es)
    {
        if (_profiles.TryGetValue(game, out var existing))
        {
            return existing;
        }

        var adapter = DefaultAdapters.All.First(a => a.Game == game);
        return new GameProfile(
            game,
            adapter.Capabilities.DisplayName,
            InstallPath: null,
            MailboxPath: null,
            ScriptLogPath: null,
            PreferredProviderId: "ollama",
            PreferredModelId: null,
            AllowCloudTransmission: false,
            Language: language,
            CampaignTokenBudget: 100_000);
    }

    public async Task SaveToFileAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        var json = JsonSerializer.Serialize(_profiles.Values.OrderBy(p => p.Game), JsonOptions);
        await File.WriteAllTextAsync(tmp, json, cancellationToken).ConfigureAwait(false);
        File.Move(tmp, path, overwrite: true);
    }

    public async Task LoadFromFileAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            return;
        }

        var json = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        var loaded = JsonSerializer.Deserialize<List<GameProfile>>(json, JsonOptions) ?? [];
        _profiles.Clear();
        foreach (var profile in loaded)
        {
            _profiles[profile.Game] = profile;
        }
    }
}

public sealed record StagedFileEntry(string RelativePath, long SizeBytes, string Sha256Hex);

public sealed record StagingManifest(
    string ProtocolVersion,
    GameId Game,
    DateTimeOffset CreatedUtc,
    string Notes,
    IReadOnlyList<StagedFileEntry> Files);

// Stages mod Lua scripts and a SHA-256 manifest in an isolated directory ready for RPFM packing.
// Never writes directly to Steam game directories.
public static class ModStagingExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static async Task<StagingManifest> ExportAsync(
        GameId game,
        string sourceDirectory,
        string outputDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        if (!Directory.Exists(sourceDirectory))
        {
            throw new DirectoryNotFoundException($"No existe la carpeta de plantillas: {sourceDirectory}");
        }

        var outRoot = Path.GetFullPath(outputDirectory);
        var dataDir = Path.Combine(outRoot, "data", "script", "campaign", "mod");
        Directory.CreateDirectory(dataDir);

        var entries = new List<StagedFileEntry>();
        foreach (var srcFile in Directory.GetFiles(sourceDirectory, "*", SearchOption.TopDirectoryOnly)
                     .OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var ext = Path.GetExtension(srcFile);
            if (!ext.Equals(".lua", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".md", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fileName = Path.GetFileName(srcFile);
            var isLua = ext.Equals(".lua", StringComparison.OrdinalIgnoreCase);
            var destDir = isLua ? dataDir : outRoot;
            var destFile = Path.Combine(destDir, fileName);
            File.Copy(srcFile, destFile, overwrite: true);

            var content = await File.ReadAllTextAsync(destFile, cancellationToken).ConfigureAwait(false);
            var digest = ProposalIntegrity.Fingerprint(content);
            var rel = Path.GetRelativePath(outRoot, destFile).Replace('\\', '/');
            entries.Add(new StagedFileEntry(rel, digest.SizeBytes, digest.Sha256Hex));
        }

        var manifest = new StagingManifest(
            BridgeProtocol.CurrentVersion,
            game,
            DateTimeOffset.UtcNow,
            "Isolated staging package. Pack Lua files into a mod .pack using RPFM before in-game testing.",
            entries);

        var manifestPath = Path.Combine(outRoot, "manifest.json");
        var tmp = $"{manifestPath}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllTextAsync(tmp, JsonSerializer.Serialize(manifest, JsonOptions), cancellationToken).ConfigureAwait(false);
        File.Move(tmp, manifestPath, overwrite: true);
        return manifest;
    }

    public static async Task<bool> VerifyManifestAsync(string stagingDirectory, CancellationToken cancellationToken = default)
    {
        var manifestPath = Path.Combine(stagingDirectory, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            return false;
        }

        var json = await File.ReadAllTextAsync(manifestPath, cancellationToken).ConfigureAwait(false);
        var manifest = JsonSerializer.Deserialize<StagingManifest>(json, JsonOptions);
        if (manifest is null)
        {
            return false;
        }

        foreach (var entry in manifest.Files)
        {
            var full = Path.GetFullPath(Path.Combine(stagingDirectory, entry.RelativePath));
            if (!full.StartsWith(Path.GetFullPath(stagingDirectory), StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
            {
                return false;
            }

            var content = await File.ReadAllTextAsync(full, cancellationToken).ConfigureAwait(false);
            if (!ProposalIntegrity.Verify(content, entry.Sha256Hex))
            {
                return false;
            }
        }

        return true;
    }
}
