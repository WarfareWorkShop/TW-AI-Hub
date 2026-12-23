using System.Globalization;
using System.Text.Json;
using TWAIHub.Contracts;
using TWAIHub.Core;

namespace TWAIHub.Adapters;

// === ROME II FEATURE CONFIG WRITER (live C# <-> Lua toggle sync without rebuilding .pack) ===
public static class Rome2FeatureConfigWriter
{
    public const string ConfigFileName = "twai_rome2_config.txt";

    public static string GetConfigPath(string gameRootDirectory) =>
        Path.Combine(Path.GetFullPath(gameRootDirectory), ConfigFileName);

    public static void Write(string gameRootDirectory, ModFeaturesConfig config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameRootDirectory);
        ArgumentNullException.ThrowIfNull(config);
        Directory.CreateDirectory(gameRootDirectory);

        var lines = new[]
        {
            $"planner={(config.EnableSpatialPlanner ? 1 : 0)}",
            $"extender={(config.EnableExtenderBridge ? 1 : 0)}",
            $"diplomacy={(config.EnableLivingDiplomacy ? 1 : 0)}",
            $"console={(config.EnableSafeConsole ? 1 : 0)}",
            $"battle={(config.EnableBattleMode ? 1 : 0)}",
            $"battle_l2={(config.EnableBattleLevel2 ? 1 : 0)}"
        };
        var path = GetConfigPath(gameRootDirectory);
        var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        File.WriteAllLines(tmp, lines);
        File.Move(tmp, path, overwrite: true);
    }

    public static ModFeaturesConfig ReadOrDefault(string gameRootDirectory)
    {
        var path = GetConfigPath(gameRootDirectory);
        if (!File.Exists(path))
        {
            return ModFeaturesConfig.AllEnabled;
        }

        var map = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in File.ReadLines(path))
        {
            var idx = raw.IndexOf('=');
            if (idx <= 0) continue;
            var k = raw[..idx].Trim();
            var v = raw[(idx + 1)..].Trim();
            map[k] = v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        return new ModFeaturesConfig(
            EnableSpatialPlanner: map.GetValueOrDefault("planner", true),
            EnableExtenderBridge: map.GetValueOrDefault("extender", true),
            EnableLivingDiplomacy: map.GetValueOrDefault("diplomacy", true),
            EnableSafeConsole: map.GetValueOrDefault("console", true),
            EnableBattleMode: map.GetValueOrDefault("battle", true),
            EnableBattleLevel2: map.GetValueOrDefault("battle_l2", true));
    }
}

// === ROME II CLONE #1: Spatial State & Planner (MIT pattern: JosipTheorem/total-war-attila-llm-ai) ===
public sealed record Rome2EngineStateSnapshot(
    string ProtocolVersion,
    string Game,
    string CampaignId,
    int Turn,
    string Faction,
    int Treasury,
    int RegionCount,
    int ArmyCount,
    IReadOnlyList<string> Regions,
    IReadOnlyList<string> Wars);

public static class Rome2SpatialAndPlanner
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static Rome2EngineStateSnapshot? ReadStateSnapshot(string stateJsonPath)
    {
        if (string.IsNullOrWhiteSpace(stateJsonPath) || !File.Exists(stateJsonPath))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(stateJsonPath);
            return JsonSerializer.Deserialize<Rome2EngineStateSnapshot>(json, JsonOptions);
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return null;
        }
    }

    public static SpatialSnapshot BuildSpatialSnapshot(Rome2EngineStateSnapshot state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var nodes = new List<SpatialNode>();

        for (var i = 0; i < Math.Min(state.Regions.Count, 8); i++)
        {
            nodes.Add(new SpatialNode(
                $"r2-reg-{i}",
                state.Regions[i],
                1 + (i % 4) * 2,
                1 + (i / 4) * 2,
                state.Faction,
                i == 0 ? "capital" : "settlement",
                true));
        }

        if (state.ArmyCount > 0)
        {
            nodes.Add(new SpatialNode("r2-armies", $"Forces ({state.ArmyCount})", 4, 4, state.Faction, "army", true));
        }

        for (var j = 0; j < Math.Min(state.Wars.Count, 4); j++)
        {
            nodes.Add(new SpatialNode(
                $"r2-war-{j}",
                state.Wars[j],
                9 + (j % 2) * 2,
                1 + (j / 2) * 2,
                state.Wars[j],
                "army",
                true));
        }

        return new SpatialSnapshot(GameId.Rome2, state.CampaignId, state.Faction, 14, 6, nodes);
    }

    public static StrategicPlan CreateCampaignPlan(Rome2EngineStateSnapshot state, ContentLanguage language, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(state);
        var en = language == ContentLanguage.En;
        var planner = new StrategicPlanner(reviewIntervalTurns: 5);
        var stance = state.Wars.Count > 1 ? (en ? "Defensive" : "Defensiva") : (en ? "Balanced" : "Equilibrada");
        var objective = state.CampaignId switch
        {
            "rome2-empire_divided" => en ? "Stabilize breakaway frontiers and secure trade hubs." : "Estabilizar las fronteras secesionistas y asegurar rutas comerciales.",
            "rome2-caesar_in_gaul" => en ? "Divide rival tribes and secure fortified winter quarters." : "Dividir a las tribus rivales y asegurar cuarteles fortificados.",
            "rome2-hannibal_at_the_gates" => en ? "Contest Iberia/Italy sea lanes and court regional allies." : "Disputar Hispania/Italia y sumar aliados regionales.",
            "rome2-wrath_of_sparta" => en ? "Preserve Hellenic hegemony and guard key coastal passes." : "Preservar la hegemonía helena y vigilar pasos costeros.",
            "rome2-imperator_augustus" => en ? "Consolidate triumvirate provinces before decisive civil war." : "Consolidar provincias triunvirales antes del choque decisivo.",
            _ => en ? "Expand trade routes and defend core Mediterranean provinces." : "Ampliar rutas comerciales y defender provincias mediterráneas clave."
        };
        IReadOnlyList<string> milestones = state.Wars.Count > 0
            ? [en ? $"Address war vs {state.Wars[0]}" : $"Atender guerra contra {state.Wars[0]}", en ? $"Treasury={state.Treasury}" : $"Tesoro={state.Treasury}"]
            : [en ? "Secure trade pacts" : "Asegurar pactos comerciales", en ? $"Hold {state.RegionCount} regions" : $"Sostener {state.RegionCount} regiones"];

        return planner.CreateInitialPlan(GameId.Rome2, state.CampaignId, state.Faction, stance, objective, milestones, state.Turn, nowUtc);
    }
}

// === ROME II CLONE #2: Safe Script Extender Bridge (MIT-inspired alternative to rfuzzo/TWASE; zero DLLs) ===
public sealed record Rome2ExtenderHealth(
    bool PackInstalled,
    bool EventsLogPresent,
    bool StateSnapshotPresent,
    bool AcksLogPresent,
    int AckCount,
    int? LastTurn,
    string? LastFaction);

public sealed class Rome2ExtenderBridge
{
    public Rome2ExtenderBridge(string gameRootDirectory)
    {
        Writer = new Rome2CommandWriter(gameRootDirectory);
        PackPath = Path.Combine(Writer.GameRootDirectory, "data", Rome2ModInstaller.PackFileName);
    }

    public Rome2CommandWriter Writer { get; }
    public string PackPath { get; }

    public Rome2ExtenderHealth CheckHealth()
    {
        var state = Rome2SpatialAndPlanner.ReadStateSnapshot(Writer.StatePath);
        var acks = Writer.ReadAcks();
        return new Rome2ExtenderHealth(
            PackInstalled: File.Exists(PackPath),
            EventsLogPresent: File.Exists(Writer.EventsPath),
            StateSnapshotPresent: state is not null,
            AcksLogPresent: File.Exists(Writer.AcksPath),
            AckCount: acks.Count,
            LastTurn: state?.Turn,
            LastFaction: state?.Faction);
    }

    public async Task<string> SendPingAsync(string factionKey = "rom_rome", CancellationToken cancellationToken = default)
    {
        var msgId = $"ping-{Guid.NewGuid().ToString("N")[..8]}";
        var line = Rome2CommandWriter.FormatCommandLine(msgId, "ping", factionKey, factionKey, 0, "healthcheck");
        await File.AppendAllTextAsync(Writer.CommandsPath, line + "\n", cancellationToken).ConfigureAwait(false);
        return msgId;
    }

    public async Task<string> RequestSnapshotAsync(string factionKey = "rom_rome", CancellationToken cancellationToken = default)
    {
        var msgId = $"snap-{Guid.NewGuid().ToString("N")[..8]}";
        var line = Rome2CommandWriter.FormatCommandLine(msgId, "snapshot", factionKey, factionKey, 0, "state");
        await File.AppendAllTextAsync(Writer.CommandsPath, line + "\n", cancellationToken).ConfigureAwait(false);
        return msgId;
    }

    public async Task<string> SendNotifyAsync(string message, string factionKey = "rom_rome", CancellationToken cancellationToken = default)
    {
        var msgId = $"ntf-{Guid.NewGuid().ToString("N")[..8]}";
        var line = Rome2CommandWriter.FormatCommandLine(msgId, "notify", factionKey, factionKey, 0, message);
        await File.AppendAllTextAsync(Writer.CommandsPath, line + "\n", cancellationToken).ConfigureAwait(false);
        return msgId;
    }
}

// === ROME II CLONE #3: Living Diplomacy (clean-room equivalent tailored to Rome II factions & soul.md) ===
public sealed class Rome2LivingDiplomacy
{
    private readonly SqliteMemoryStore _sqlite;
    private readonly FactionPersonaRegistry _personas;
    private readonly TimeProvider _timeProvider;

    public Rome2LivingDiplomacy(
        SqliteMemoryStore sqlite,
        FactionPersonaRegistry? personas = null,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(sqlite);
        _sqlite = sqlite;
        _personas = personas ?? new FactionPersonaRegistry();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public FactionInboxMessage RecordCampaignEventDispatch(
        BridgeRequest request,
        string? aiReplyText,
        ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(request);
        var promises = _sqlite.GetPromises(GameId.Rome2, request.CampaignId, request.TargetFaction);

        var fulfilled = DiplomacyNarrativeService.EvaluateExpirations(promises, request.Turn);
        foreach (var f in fulfilled)
        {
            _sqlite.SavePromise(f);
        }

        var broken = Array.Empty<DiplomaticPromise>();
        if (request.ContextSummary?.Contains("War declared", StringComparison.OrdinalIgnoreCase) == true ||
            request.ContextSummary?.Contains("Guerra declarada", StringComparison.OrdinalIgnoreCase) == true)
        {
            var list = DiplomacyNarrativeService.EvaluateBreachesOnWar(promises, request.PlayerFaction, request.TargetFaction, request.Turn);
            foreach (var b in list)
            {
                _sqlite.SavePromise(b);
            }

            broken = [.. list];
        }

        var soulHeader = ResolveLeaderDisplay(request.TargetFaction, language);
        var body = string.IsNullOrWhiteSpace(aiReplyText)
            ? (language == ContentLanguage.En
                ? $"[{soulHeader}] {request.ContextSummary ?? request.PlayerMessage}"
                : $"[{soulHeader}] {request.ContextSummary ?? request.PlayerMessage}")
            : aiReplyText;

        var msg = DiplomacyNarrativeService.CreateProactiveDispatch(request, body, broken, language, _timeProvider.GetUtcNow());
        _sqlite.SaveInboxMessage(msg);
        return msg;
    }

    public string ResolveLeaderDisplay(string factionId, ContentLanguage language)
    {
        var match = _personas.All.FirstOrDefault(p =>
            p.Game == GameId.Rome2 &&
            string.Equals(p.FactionId, factionId, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            return factionId;
        }

        return language == ContentLanguage.En
            ? (match.LeaderNameEn ?? match.DisplayNameEn)
            : (match.LeaderNameEs ?? match.DisplayNameEs);
    }
}

// === ROME II CLONE #4: Safe Consul Console (clean-room equivalent of ConsulScriptum; zero GPL-3.0) ===
public sealed class Rome2ConsulConsole
{
    private readonly SafeCampaignConsole _inner;
    private readonly Rome2ExtenderBridge? _extender;
    private readonly SqliteMemoryStore? _sqlite;
    private readonly TimeProvider _timeProvider;

    public Rome2ConsulConsole(
        SqliteMemoryStore? sqlite = null,
        Rome2ExtenderBridge? extender = null,
        TimeProvider? timeProvider = null)
    {
        _sqlite = sqlite;
        _extender = extender;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _inner = new SafeCampaignConsole(sqlite, extender?.Writer, _timeProvider);
    }

    public async Task<ConsoleCommandResult> ExecuteAsync(
        string rawCommand,
        string activeCampaignId,
        ContentLanguage language,
        CancellationToken cancellationToken = default)
    {
        var en = language == ContentLanguage.En;
        var trimmed = rawCommand?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return await _inner.ExecuteAsync(trimmed, GameId.Rome2, activeCampaignId, language, cancellationToken).ConfigureAwait(false);
        }

        var parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var verb = parts[0].ToLowerInvariant();
        ConsoleCommandResult result;

        switch (verb)
        {
            case "ping":
                if (_extender is null)
                {
                    result = new ConsoleCommandResult(false, trimmed, en ? "Rome II directory not configured." : "Directorio de Rome II no configurado.");
                    break;
                }

                var pingId = await _extender.SendPingAsync(parts.Length >= 2 ? parts[1] : "rom_rome", cancellationToken).ConfigureAwait(false);
                result = new ConsoleCommandResult(true, trimmed, en ? $"Queued Rome II ping: {pingId}" : $"Ping encolado para Rome II: {pingId}");
                break;

            case "snapshot":
                if (_extender is null)
                {
                    result = new ConsoleCommandResult(false, trimmed, en ? "Rome II directory not configured." : "Directorio de Rome II no configurado.");
                    break;
                }

                var snapId = await _extender.RequestSnapshotAsync(parts.Length >= 2 ? parts[1] : "rom_rome", cancellationToken).ConfigureAwait(false);
                result = new ConsoleCommandResult(true, trimmed, en ? $"Queued Rome II snapshot request: {snapId}" : $"Solicitud de snapshot encolada para Rome II: {snapId}");
                break;

            case "notify":
                if (_extender is null || parts.Length < 2)
                {
                    result = new ConsoleCommandResult(false, trimmed, en ? "Usage: notify <message>" : "Uso: notify <mensaje>");
                    break;
                }

                var ntfId = await _extender.SendNotifyAsync(string.Join(' ', parts.Skip(1)), cancellationToken: cancellationToken).ConfigureAwait(false);
                result = new ConsoleCommandResult(true, trimmed, en ? $"Queued Rome II notice: {ntfId}" : $"Aviso encolado para Rome II: {ntfId}");
                break;

            case "r2state":
                result = FormatEngineState(trimmed, language);
                break;

            default:
                return await _inner.ExecuteAsync(trimmed, GameId.Rome2, activeCampaignId, language, cancellationToken).ConfigureAwait(false);
        }

        _sqlite?.RecordConsoleCommand(_timeProvider.GetUtcNow(), trimmed, result.Success, result.Output);
        return result;
    }

    private ConsoleCommandResult FormatEngineState(string cmd, ContentLanguage language)
    {
        var en = language == ContentLanguage.En;
        if (_extender is null)
        {
            return new ConsoleCommandResult(false, cmd, en ? "Rome II directory not configured." : "Directorio de Rome II no configurado.");
        }

        var health = _extender.CheckHealth();
        var state = Rome2SpatialAndPlanner.ReadStateSnapshot(_extender.Writer.StatePath);
        if (state is null)
        {
            return new ConsoleCommandResult(
                true,
                cmd,
                en
                    ? $"PackInstalled={health.PackInstalled} | EventsLog={health.EventsLogPresent} | Acks={health.AckCount} | StateSnapshot=none (run a turn or 'snapshot')."
                    : $"PackInstalado={health.PackInstalled} | LogEventos={health.EventsLogPresent} | ACKs={health.AckCount} | SnapshotEstado=ninguno (pasa turno o ejecuta 'snapshot').");
        }

        var map = SpatialAsciiMapBuilder.Render(Rome2SpatialAndPlanner.BuildSpatialSnapshot(state), language);
        var summary = string.Format(
            CultureInfo.InvariantCulture,
            "Pack={0} | Campaign={1} | Turn={2} | Faction={3} | Treasury={4} | Regions={5} | Armies={6} | Wars={7} | ACKs={8}",
            health.PackInstalled, state.CampaignId, state.Turn, state.Faction, state.Treasury, state.RegionCount, state.ArmyCount, state.Wars.Count, health.AckCount);
        return new ConsoleCommandResult(true, cmd, $"{summary}{Environment.NewLine}{map}");
    }
}
