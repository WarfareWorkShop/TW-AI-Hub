using System.Text.Json;
using TWAIHub.Contracts;

namespace TWAIHub.Core;

public sealed class CampaignMemoryStore : ICampaignMemoryStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly Lock _gate = new();
    private readonly List<FactionMemoryEntry> _entries = [];
    private readonly int _maxEntriesPerFaction;

    public CampaignMemoryStore(int maxEntriesPerFaction = 32)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxEntriesPerFaction);
        _maxEntriesPerFaction = maxEntriesPerFaction;
    }

    public void Record(FactionMemoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.CampaignId);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.FactionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.Summary);

        lock (_gate)
        {
            _entries.Add(entry);
            var matching = _entries
                .Where(e => e.Game == entry.Game &&
                            string.Equals(e.CampaignId, entry.CampaignId, StringComparison.Ordinal) &&
                            string.Equals(e.FactionId, entry.FactionId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(e => e.Turn)
                .ThenBy(e => e.RecordedUtc)
                .ToList();

            if (matching.Count > _maxEntriesPerFaction)
            {
                var toRemove = matching.Take(matching.Count - _maxEntriesPerFaction).ToHashSet();
                _entries.RemoveAll(e => toRemove.Contains(e));
            }
        }
    }

    public IReadOnlyList<FactionMemoryEntry> GetRecent(GameId game, string campaignId, string factionId, int limit = 8)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        lock (_gate)
        {
            return _entries
                .Where(e => e.Game == game &&
                            string.Equals(e.CampaignId, campaignId, StringComparison.Ordinal) &&
                            string.Equals(e.FactionId, factionId, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(e => e.Turn)
                .ThenByDescending(e => e.RecordedUtc)
                .Take(limit)
                .Reverse()
                .ToList();
        }
    }

    public string ExportJson()
    {
        lock (_gate)
        {
            return JsonSerializer.Serialize(_entries, JsonOptions);
        }
    }

    public void ImportJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var loaded = JsonSerializer.Deserialize<List<FactionMemoryEntry>>(json, JsonOptions) ?? [];
        lock (_gate)
        {
            _entries.Clear();
            _entries.AddRange(loaded);
        }
    }

    public async Task SaveToFileAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tmpPath = $"{path}.{Guid.NewGuid():N}.tmp";
        var json = ExportJson();
        await File.WriteAllTextAsync(tmpPath, json, cancellationToken).ConfigureAwait(false);
        File.Move(tmpPath, path, overwrite: true);
    }

    public async Task LoadFromFileAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            return;
        }

        var json = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        ImportJson(json);
    }
}
