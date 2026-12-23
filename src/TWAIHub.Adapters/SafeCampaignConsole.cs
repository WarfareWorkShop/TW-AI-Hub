using System.Globalization;
using TWAIHub.Contracts;
using TWAIHub.Core;

namespace TWAIHub.Adapters;

// Clean-room live campaign sandbox & diagnostic console (inspired by public Consul Scriptum
// workflows, ZERO GPL-3.0 code copied). Strictly whitelisted structured commands — no raw eval!
public sealed class SafeCampaignConsole
{
    private readonly SqliteMemoryStore? _sqlite;
    private readonly Rome2CommandWriter? _rome2Writer;
    private readonly TimeProvider _timeProvider;

    public SafeCampaignConsole(
        SqliteMemoryStore? sqlite = null,
        Rome2CommandWriter? rome2Writer = null,
        TimeProvider? timeProvider = null)
    {
        _sqlite = sqlite;
        _rome2Writer = rome2Writer;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<ConsoleCommandResult> ExecuteAsync(
        string rawCommand,
        GameId activeGame,
        string activeCampaignId,
        ContentLanguage language,
        CancellationToken cancellationToken = default)
    {
        var en = language == ContentLanguage.En;
        var trimmed = rawCommand?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return new ConsoleCommandResult(false, string.Empty, en ? "Empty command. Type 'help'." : "Comando vacío. Escribe 'help'.");
        }

        var parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var verb = parts[0].ToLowerInvariant();
        ConsoleCommandResult result;

        switch (verb)
        {
            case "help":
                result = new ConsoleCommandResult(true, trimmed, BuildHelp(en));
                break;

            case "status":
                result = BuildStatus(trimmed, activeGame, activeCampaignId, en);
                break;

            case "events":
                result = ReadRecentEvents(trimmed, en);
                break;

            case "acks":
                result = ReadRecentAcks(trimmed, en);
                break;

            case "map":
                result = RenderDemoMap(trimmed, activeGame, activeCampaignId, language);
                break;

            case "war":
            case "trade":
            case "peace":
            case "alliance":
                result = await QueueDiplomacyActionAsync(trimmed, verb, parts, activeGame, activeCampaignId, en, cancellationToken).ConfigureAwait(false);
                break;

            case "gift":
                result = await QueueGiftActionAsync(trimmed, parts, activeGame, activeCampaignId, en, cancellationToken).ConfigureAwait(false);
                break;

            case "promise":
                result = RecordPromiseCommand(trimmed, parts, activeGame, activeCampaignId, en);
                break;

            case "promises":
                result = ListPromisesCommand(trimmed, activeGame, activeCampaignId, en);
                break;

            case "break":
                result = BreakPromiseCommand(trimmed, parts, activeGame, activeCampaignId, en);
                break;

            case "plan":
                result = ShowOrCreatePlanCommand(trimmed, parts, activeGame, activeCampaignId, language);
                break;

            case "inbox":
                result = ListInboxCommand(trimmed, activeGame, activeCampaignId, en);
                break;

            case "read":
                result = MarkInboxReadCommand(trimmed, parts, en);
                break;

            case "soul":
                result = ShowSoulCommand(trimmed, parts, language);
                break;

            case "history":
                result = ListHistoryCommand(trimmed, parts, en);
                break;

            case "loadstring":
            case "dofile":
            case "eval":
            case "exec":
            case "require":
                result = new ConsoleCommandResult(
                    false,
                    trimmed,
                    en ? $"Blocked unsafe directive '{verb}'. Arbitrary script execution is strictly disabled."
                       : $"Directiva insegura bloqueada '{verb}'. La ejecución arbitraria de scripts está estrictamente desactivada.");
                break;

            default:
                result = new ConsoleCommandResult(
                    false,
                    trimmed,
                    en ? $"Unknown or disallowed command '{verb}'. Arbitrary Lua eval is disabled by design. Type 'help'."
                       : $"Comando desconocido o no permitido '{verb}'. La ejecución Lua arbitraria está desactivada por diseño. Escribe 'help'.");
                break;
        }

        _sqlite?.RecordConsoleCommand(_timeProvider.GetUtcNow(), trimmed, result.Success, result.Output);
        return result;
    }

    private ConsoleCommandResult BuildStatus(string cmd, GameId game, string camp, bool en)
    {
        var promises = _sqlite?.GetPromises(game, camp).Count ?? 0;
        var inbox = _sqlite?.GetInboxMessages(game, camp).Count ?? 0;
        var acks = _rome2Writer?.ReadAcks().Count ?? 0;
        var msg = en
            ? $"Game={game} | Campaign={camp} | SQLite={_sqlite is not null} | Promises={promises} | Inbox={inbox} | Rome2Acks={acks}"
            : $"Juego={game} | Campaña={camp} | SQLite={_sqlite is not null} | Promesas={promises} | Buzón={inbox} | ACKsRome2={acks}";
        return new ConsoleCommandResult(true, cmd, msg);
    }

    private ConsoleCommandResult ReadRecentEvents(string cmd, bool en)
    {
        if (_rome2Writer is null || !File.Exists(_rome2Writer.EventsPath))
        {
            return new ConsoleCommandResult(false, cmd, en ? "No Rome II events log found." : "No se encontró twai_rome2_events.log.");
        }

        var tail = File.ReadLines(_rome2Writer.EventsPath).TakeLast(10).ToArray();
        return new ConsoleCommandResult(true, cmd, tail.Length == 0 ? "(empty)" : string.Join(Environment.NewLine, tail));
    }

    private ConsoleCommandResult ReadRecentAcks(string cmd, bool en)
    {
        if (_rome2Writer is null)
        {
            return new ConsoleCommandResult(false, cmd, en ? "Rome II game directory not configured." : "Directorio de Rome II no configurado.");
        }

        var acks = _rome2Writer.ReadAcks();
        return new ConsoleCommandResult(
            true,
            cmd,
            acks.Count == 0
                ? (en ? "No ACK entries yet." : "Aún no hay entradas ACK.")
                : string.Join(Environment.NewLine, acks.TakeLast(10).Select(a => $"{a.MessageId} | {a.Status} | {a.Detail}")));
    }

    private static ConsoleCommandResult RenderDemoMap(string cmd, GameId game, string camp, ContentLanguage language)
    {
        var viewer = GameCatalog.GetDefaultFaction(game)?.Id ?? "player";
        var rival = GameCatalog.GetFactions(game).Skip(1).FirstOrDefault()?.Id ?? "rival";
        var snapshot = new SpatialSnapshot(
            game,
            camp,
            viewer,
            14,
            6,
            [
                new SpatialNode("n1", "Capital", 2, 2, viewer, "capital", true),
                new SpatialNode("n2", "Legio I", 4, 2, viewer, "army", true),
                new SpatialNode("n3", "Portus", 2, 4, viewer, "port", true),
                new SpatialNode("n4", "Border Fort", 8, 2, rival, "settlement", true),
                new SpatialNode("n5", "Rival Host", 9, 3, rival, "army", true),
                new SpatialNode("n6", "Distant City", 12, 4, rival, "capital", false)
            ]);
        return new ConsoleCommandResult(true, cmd, SpatialAsciiMapBuilder.Render(snapshot, language));
    }

    private async Task<ConsoleCommandResult> QueueDiplomacyActionAsync(
        string cmd, string verb, string[] parts, GameId game, string camp, bool en, CancellationToken ct)
    {
        if (parts.Length < 3)
        {
            return new ConsoleCommandResult(false, cmd, en ? $"Usage: {verb} <factionA> <factionB>" : $"Uso: {verb} <faccionA> <faccionB>");
        }

        if (!IsSafeToken(parts[1]) || !IsSafeToken(parts[2]))
        {
            return new ConsoleCommandResult(false, cmd, en ? "Invalid faction identifier (allowed: letters, digits, _, -, .)." : "Identificador de facción inválido (permitidos: letras, dígitos, _, -, .).");
        }

        var action = verb switch
        {
            "war" => "declare_war",
            "trade" => "propose_trade",
            "peace" => "propose_peace",
            "alliance" => "propose_alliance",
            _ => BridgeProtocol.NoAction
        };

        var msgId = $"con-{Guid.NewGuid().ToString("N")[..8]}";
        var line = Rome2CommandWriter.FormatCommandLine(msgId, action, parts[1], parts[2], 0, $"Console: {verb}");
        if (_rome2Writer is not null && game == GameId.Rome2)
        {
            await File.AppendAllTextAsync(_rome2Writer.CommandsPath, line + "\n", ct).ConfigureAwait(false);
        }

        // Automatic promise breach detection when declaring war!
        var breachNote = string.Empty;
        if (verb == "war" && _sqlite is not null)
        {
            var active = _sqlite.GetPromises(game, camp);
            var broken = DiplomacyNarrativeService.EvaluateBreachesOnWar(active, parts[1], parts[2], 1);
            foreach (var b in broken)
            {
                _sqlite.SavePromise(b);
            }

            if (broken.Count > 0)
            {
                breachNote = en ? $" | Broken promises: {broken.Count}" : $" | Promesas rotas: {broken.Count}";
            }
        }

        return new ConsoleCommandResult(
            true,
            cmd,
            (en ? $"Queued safe command: {line}" : $"Comando seguro encolado: {line}") + breachNote,
            line);
    }

    private async Task<ConsoleCommandResult> QueueGiftActionAsync(
        string cmd, string[] parts, GameId game, string camp, bool en, CancellationToken ct)
    {
        if (parts.Length < 4 || !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var amount) || amount <= 0 || amount > Rome2CommandWriter.MaxGiftAmount)
        {
            return new ConsoleCommandResult(false, cmd, en
                ? $"Usage: gift <factionA> <factionB> <1..{Rome2CommandWriter.MaxGiftAmount}>"
                : $"Uso: gift <faccionA> <faccionB> <1..{Rome2CommandWriter.MaxGiftAmount}>");
        }

        if (!IsSafeToken(parts[1]) || !IsSafeToken(parts[2]))
        {
            return new ConsoleCommandResult(false, cmd, en ? "Invalid faction identifier." : "Identificador de facción inválido.");
        }

        var msgId = $"con-{Guid.NewGuid().ToString("N")[..8]}";
        var line = Rome2CommandWriter.FormatCommandLine(msgId, "send_gift", parts[1], parts[2], amount, $"Gift {amount}");
        if (_rome2Writer is not null && game == GameId.Rome2)
        {
            await File.AppendAllTextAsync(_rome2Writer.CommandsPath, line + "\n", ct).ConfigureAwait(false);
        }

        _ = camp;
        return new ConsoleCommandResult(true, cmd, en ? $"Queued safe gift: {line}" : $"Regalo seguro encolado: {line}", line);
    }

    private ConsoleCommandResult RecordPromiseCommand(string cmd, string[] parts, GameId game, string camp, bool en)
    {
        if (_sqlite is null)
        {
            return new ConsoleCommandResult(false, cmd, en ? "SQLite store required." : "Se requiere SQLite.");
        }

        if (parts.Length < 6 || !Enum.TryParse<PromiseKind>(parts[3], true, out var kind) || !int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out var duration) || duration <= 0)
        {
            return new ConsoleCommandResult(false, cmd, en
                ? "Usage: promise <fromFaction> <toFaction> <Peace|Trade|NonAggression|Alliance|Tribute> <turns> <summary...>"
                : "Uso: promise <faccionA> <faccionB> <Peace|Trade|NonAggression|Alliance|Tribute> <turnos> <resumen...>");
        }

        var summary = string.Join(' ', parts.Skip(5));
        var p = new DiplomaticPromise(
            $"prm-{Guid.NewGuid().ToString("N")[..8]}",
            game, camp, parts[1], parts[2], kind, 1, 1 + duration, PromiseStatus.Active, summary, _timeProvider.GetUtcNow());
        _sqlite.SavePromise(p);
        return new ConsoleCommandResult(true, cmd, en ? $"Promise saved: {p.Id}" : $"Promesa guardada: {p.Id}");
    }

    private ConsoleCommandResult ListPromisesCommand(string cmd, GameId game, string camp, bool en)
    {
        if (_sqlite is null)
        {
            return new ConsoleCommandResult(false, cmd, en ? "SQLite store required." : "Se requiere SQLite.");
        }

        var list = _sqlite.GetPromises(game, camp);
        return new ConsoleCommandResult(
            true,
            cmd,
            list.Count == 0
                ? (en ? "No promises recorded." : "No hay promesas registradas.")
                : string.Join(Environment.NewLine, list.Select(p => $"{p.Id} | [{p.Status}] {p.Kind} {p.FromFaction}->{p.ToFaction} (T{p.PromisedTurn}-T{p.ExpiresTurn}) {p.Summary}")));
    }

    private ConsoleCommandResult BreakPromiseCommand(string cmd, string[] parts, GameId game, string camp, bool en)
    {
        if (_sqlite is null || parts.Length < 2)
        {
            return new ConsoleCommandResult(false, cmd, en ? "Usage: break <promiseId>" : "Uso: break <promiseId>");
        }

        var match = _sqlite.GetPromises(game, camp).FirstOrDefault(p => string.Equals(p.Id, parts[1], StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            return new ConsoleCommandResult(false, cmd, en ? $"Promise not found: {parts[1]}" : $"Promesa no encontrada: {parts[1]}");
        }

        _sqlite.SavePromise(match with { Status = PromiseStatus.Broken, UpdatedUtc = _timeProvider.GetUtcNow() });
        return new ConsoleCommandResult(true, cmd, en ? $"Marked broken: {match.Id}" : $"Marcada como rota: {match.Id}");
    }

    private ConsoleCommandResult ShowOrCreatePlanCommand(string cmd, string[] parts, GameId game, string camp, ContentLanguage language)
    {
        var en = language == ContentLanguage.En;
        if (_sqlite is null)
        {
            return new ConsoleCommandResult(false, cmd, en ? "SQLite store required." : "Se requiere SQLite.");
        }

        var planner = new StrategicPlanner();
        if (parts.Length >= 5 && string.Equals(parts[1], "review", StringComparison.OrdinalIgnoreCase))
        {
            var reviewFaction = parts[2];
            if (!IsSafeToken(reviewFaction))
            {
                return new ConsoleCommandResult(false, cmd, en ? "Invalid faction identifier." : "Identificador de facción inválido.");
            }

            var stance = parts[3];
            var objective = string.Join(' ', parts.Skip(4));
            var existing = _sqlite.GetStrategicPlan(game, camp, reviewFaction)
                           ?? planner.CreateInitialPlan(game, camp, reviewFaction, stance, objective, [], 1, _timeProvider.GetUtcNow());
            var reviewed = planner.CompleteReview(existing, existing.NextReviewTurn, stance, objective, existing.Milestones, _timeProvider.GetUtcNow());
            _sqlite.SaveStrategicPlan(reviewed);
            return new ConsoleCommandResult(true, cmd, StrategicPlanner.FormatSummary(reviewed, language));
        }

        var faction = parts.Length >= 2 ? parts[1] : GameCatalog.GetDefaultFaction(game)?.Id ?? "player";
        var plan = _sqlite.GetStrategicPlan(game, camp, faction);
        if (plan is null)
        {
            plan = planner.CreateInitialPlan(
                game, camp, faction,
                "Mercantile",
                en ? "Secure borders and expand profitable trade routes." : "Asegurar fronteras y ampliar rutas comerciales.",
                en ? ["Confirm garrison", "Seek trade pact"] : ["Asegurar guarnición", "Buscar pacto comercial"],
                1, _timeProvider.GetUtcNow());
            _sqlite.SaveStrategicPlan(plan);
        }

        return new ConsoleCommandResult(true, cmd, StrategicPlanner.FormatSummary(plan, language));
    }

    private ConsoleCommandResult MarkInboxReadCommand(string cmd, string[] parts, bool en)
    {
        if (_sqlite is null || parts.Length < 2)
        {
            return new ConsoleCommandResult(false, cmd, en ? "Usage: read <inboxMessageId>" : "Uso: read <idMensajeBuzon>");
        }

        _sqlite.UpdateInboxStatus(parts[1], InboxStatus.Read);
        return new ConsoleCommandResult(true, cmd, en ? $"Marked read: {parts[1]}" : $"Marcado como leído: {parts[1]}");
    }

    private static ConsoleCommandResult ShowSoulCommand(string cmd, string[] parts, ContentLanguage language)
    {
        var en = language == ContentLanguage.En;
        if (parts.Length < 2)
        {
            return new ConsoleCommandResult(false, cmd, en ? "Usage: soul <leaderId> [strategyId]" : "Uso: soul <leaderId> [strategyId]");
        }

        var registry = new FactionPersonaRegistry();
        var strategyId = parts.Length >= 3 ? parts[2] : FactionPersonaRegistry.GetCharacterTraitStrategyId(parts[1]);
        var soul = registry.BuildSoulMarkdown(parts[1], strategyId, language);
        return soul is null
            ? new ConsoleCommandResult(false, cmd, en ? $"Persona not found: {parts[1]}" : $"Personalidad no encontrada: {parts[1]}")
            : new ConsoleCommandResult(true, cmd, soul);
    }

    private ConsoleCommandResult ListHistoryCommand(string cmd, string[] parts, bool en)
    {
        if (_sqlite is null)
        {
            return new ConsoleCommandResult(false, cmd, en ? "SQLite store required." : "Se requiere SQLite.");
        }

        var limit = parts.Length >= 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? Math.Clamp(parsed, 1, 50)
            : 15;
        var items = _sqlite.GetConsoleHistory(limit);
        return new ConsoleCommandResult(
            true,
            cmd,
            items.Count == 0
                ? (en ? "Console history is empty." : "El historial de consola está vacío.")
                : string.Join(Environment.NewLine, items.Select(h => $"{h.TimestampUtc:u} | {(h.Success ? "OK" : "ERR")} | {h.Command}")));
    }

    private static bool IsSafeToken(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 64)
        {
            return false;
        }

        foreach (var ch in value)
        {
            if (!(char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-' or '.'))
            {
                return false;
            }
        }

        return true;
    }

    private ConsoleCommandResult ListInboxCommand(string cmd, GameId game, string camp, bool en)
    {
        if (_sqlite is null)
        {
            return new ConsoleCommandResult(false, cmd, en ? "SQLite store required." : "Se requiere SQLite.");
        }

        var msgs = _sqlite.GetInboxMessages(game, camp, 20);
        return new ConsoleCommandResult(
            true,
            cmd,
            msgs.Count == 0
                ? (en ? "Inbox is empty." : "El buzón está vacío.")
                : string.Join(Environment.NewLine, msgs.Select(m => $"[{m.Status}] ({m.Kind}) {m.Subject} — {m.SenderFaction}")));
    }

    private static string BuildHelp(bool en) =>
        en
            ? "Safe Sandbox Console commands:\n  status | events | acks | map | inbox | read <id> | promises | history [n]\n  war <facA> <facB> | trade <facA> <facB> | peace <facA> <facB> | alliance <facA> <facB>\n  gift <facA> <facB> <1..50000>\n  promise <facA> <facB> <Peace|Trade|NonAggression|Alliance|Tribute> <turns> <summary>\n  break <promiseId> | plan [faction] | plan review <faction> <stance> <objective>\n  soul <leaderId> [strategyId]"
            : "Comandos de Consola Sandbox segura:\n  status | events | acks | map | inbox | read <id> | promises | history [n]\n  war <facA> <facB> | trade <facA> <facB> | peace <facA> <facB> | alliance <facA> <facB>\n  gift <facA> <facB> <1..50000>\n  promise <facA> <facB> <Peace|Trade|NonAggression|Alliance|Tribute> <turnos> <resumen>\n  break <promiseId> | plan [faccion] | plan review <faccion> <postura> <objetivo>\n  soul <leaderId> [strategyId]";
}
