using System.Text;
using System.Text.Json;
using TWAIHub.Contracts;

namespace TWAIHub.Adapters;

// Live Level 2 battlefield telemetry exported by twaihub/twai_r2_battle_vm.lua (twai_rome2_battle_state.json).
public sealed record Rome2BattleSideTelemetry(
    int Total,
    int Active,
    int Routing,
    int Infantry,
    int Missile,
    int Cavalry,
    int AvgHealthPct,
    int CenterX,
    int CenterZ,
    bool GeneralAlive,
    int GeneralHealthPct);

public sealed record Rome2BattleLiveState(
    string Version,
    string Phase,
    int ElapsedSeconds,
    bool Level2Active,
    Rome2BattleSideTelemetry? Player,
    Rome2BattleSideTelemetry? Enemy)
{
    public string FormatSummary(ContentLanguage language)
    {
        var en = language == ContentLanguage.En;
        var p = Player;
        var e = Enemy;
        if (p is null || e is null)
        {
            return string.Empty;
        }

        return en
            ? $"Live Battle Telemetry (Level 2 | phase={Phase}, t={ElapsedSeconds}s): Player active={p.Active}/{p.Total} (routing={p.Routing}, inf={p.Infantry}, mis={p.Missile}, cav={p.Cavalry}, avgHP={p.AvgHealthPct}%, general={(p.GeneralAlive ? $"{p.GeneralHealthPct}%" : "ROUTED/FALLEN")}) vs Enemy active={e.Active}/{e.Total} (routing={e.Routing}, inf={e.Infantry}, mis={e.Missile}, cav={e.Cavalry}, avgHP={e.AvgHealthPct}%, general={(e.GeneralAlive ? $"{e.GeneralHealthPct}%" : "ROUTED/FALLEN")})."
            : $"Telemetría real de batalla (Nivel 2 | fase={(Phase == "deploy" ? "despliegue" : "combate")}, t={ElapsedSeconds}s): Jugador activas={p.Active}/{p.Total} (huyendo={p.Routing}, inf={p.Infantry}, proy={p.Missile}, cab={p.Cavalry}, saludMedia={p.AvgHealthPct}%, general={(p.GeneralAlive ? $"{p.GeneralHealthPct}%" : "CAÍDO/EN HUIDA")}) contra Enemigo activas={e.Active}/{e.Total} (huyendo={e.Routing}, inf={e.Infantry}, proy={e.Missile}, cab={e.Cavalry}, saludMedia={e.AvgHealthPct}%, general={(e.GeneralAlive ? $"{e.GeneralHealthPct}%" : "CAÍDO/EN HUIDA")}).";
    }
}

// Incremental tailer for twai_rome2_battle.log and reader for twai_rome2_battle_probe.json / twai_rome2_battle_state.json.
public sealed class BattleLogTailer
{
    public const string BattleLogFileName = "twai_rome2_battle.log";
    public const string BattleProbeFileName = "twai_rome2_battle_probe.json";
    public const string BattleStateFileName = "twai_rome2_battle_state.json";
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
        BattleStatePath = Path.Combine(GameRootDirectory, BattleStateFileName);
        BattleDirectivesPath = Path.Combine(GameRootDirectory, BattleDirectivesFileName);
        if (startAtEnd && File.Exists(BattleLogPath))
        {
            _offset = new FileInfo(BattleLogPath).Length;
        }
    }

    public string GameRootDirectory { get; }
    public string BattleLogPath { get; }
    public string BattleProbePath { get; }
    public string BattleStatePath { get; }
    public string BattleDirectivesPath { get; }

    public Rome2BattleLiveState? ReadLiveBattleState()
    {
        if (!File.Exists(BattleStatePath))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(BattleStatePath, Encoding.UTF8);
            return JsonSerializer.Deserialize<Rome2BattleLiveState>(json, JsonOptions);
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return null;
        }
    }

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
