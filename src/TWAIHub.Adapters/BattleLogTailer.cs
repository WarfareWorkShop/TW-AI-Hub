using System.Text;
using System.Text.Json;
using TWAIHub.Contracts;

namespace TWAIHub.Adapters;

// Incremental tailer for twai_rome2_battle.log and reader for twai_rome2_battle_probe.json (Level 1 + Level 2 probe).
public sealed class BattleLogTailer
{
    public const string BattleLogFileName = "twai_rome2_battle.log";
    public const string BattleProbeFileName = "twai_rome2_battle_probe.json";
    public const string BattleDirectivesFileName = "twai_rome2_battle_directives.jsonl";
    private const string Marker = "[TWAI_R2_BATTLE] ";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private long _offset;
    private string _partial = string.Empty;

    public BattleLogTailer(string gameRootDirectory, bool startAtEnd = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameRootDirectory);
        GameRootDirectory = Path.GetFullPath(gameRootDirectory);
        BattleLogPath = Path.Combine(GameRootDirectory, BattleLogFileName);
        BattleProbePath = Path.Combine(GameRootDirectory, BattleProbeFileName);
        BattleDirectivesPath = Path.Combine(GameRootDirectory, BattleDirectivesFileName);
        if (startAtEnd && File.Exists(BattleLogPath))
        {
            _offset = new FileInfo(BattleLogPath).Length;
        }
    }

    public string GameRootDirectory { get; }
    public string BattleLogPath { get; }
    public string BattleProbePath { get; }
    public string BattleDirectivesPath { get; }

    public Task AppendDirectiveAsync(BattleDirectiveResult directive, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(directive);
        var cleanId = directive.EventId.Replace('|', '_').Replace('\r', ' ').Replace('\n', ' ');
        var cleanCode = directive.DirectiveCode.Replace('|', '_').Replace('\r', ' ').Replace('\n', ' ');
        var line = $"DIRECTIVE|{cleanId}|{cleanCode}|{directive.Role}{Environment.NewLine}";
        return File.AppendAllTextAsync(BattleDirectivesPath, line, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken);
    }

    public BattleProbeReport? ReadProbeReport()
    {
        if (!File.Exists(BattleProbePath))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(BattleProbePath, Encoding.UTF8);
            return JsonSerializer.Deserialize<BattleProbeReport>(json, JsonOptions);
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return null;
        }
    }

    public IReadOnlyList<BattleEventEnvelope> ReadNewEvents()
    {
        if (!File.Exists(BattleLogPath))
        {
            return [];
        }

        var info = new FileInfo(BattleLogPath);
        if (info.Length < _offset)
        {
            _offset = 0;
            _partial = string.Empty;
        }

        if (info.Length == _offset)
        {
            return [];
        }

        using var fs = new FileStream(BattleLogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        fs.Seek(_offset, SeekOrigin.Begin);
        var buf = new byte[info.Length - _offset];
        var read = fs.Read(buf, 0, buf.Length);
        _offset += read;

        var combined = _partial + Encoding.UTF8.GetString(buf, 0, read);
        var lastNl = combined.LastIndexOf('\n');
        if (lastNl < 0)
        {
            _partial = combined;
            return [];
        }

        var complete = combined[..lastNl];
        _partial = combined[(lastNl + 1)..];

        var list = new List<BattleEventEnvelope>();
        foreach (var raw in complete.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var idx = line.IndexOf(Marker, StringComparison.Ordinal);
            if (idx < 0)
            {
                continue;
            }

            var payload = line[(idx + Marker.Length)..].Trim();
            if (!payload.StartsWith('{'))
            {
                continue;
            }

            try
            {
                var ev = JsonSerializer.Deserialize<BattleEventEnvelope>(payload, JsonOptions);
                if (ev is not null && !string.IsNullOrWhiteSpace(ev.EventId))
                {
                    list.Add(ev);
                }
            }
            catch (JsonException)
            {
                // Ignore non-envelope lines.
            }
        }

        return list;
    }
}
