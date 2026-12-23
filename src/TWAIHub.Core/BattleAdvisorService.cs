using System.Text.Json;
using TWAIHub.Contracts;

namespace TWAIHub.Core;

// Level 1 + 2 + 3 Battle Advisor & Tactical Directive Coordinator.
// - Ally role: tactical counsel + optional speech aloud.
// - Enemy role: stealth tactical directives (NEVER spoken aloud so the player does not overhear them),
//               always recorded in SQLite battle_debug_log for transparent monitoring.
// - Post-battle: saves battle chronicle to faction_memories & faction_inbox so campaign diplomacy remembers battles.
public sealed class BattleAdvisorService
{
    public static readonly IReadOnlySet<string> AllowedDirectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "ADVISE_ONLY",
        "HOLD_LINE",
        "FLANK_LEFT",
        "FLANK_RIGHT",
        "PRESS_CENTER",
        "PROTECT_GENERAL",
        "REFORM_RESERVE",
        "WITHDRAW_REFORM",
        "SKIRMISH",
        "RELEASE_AI"
    };

    private readonly SqliteMemoryStore? _sqlite;
    private readonly FactionPersonaRegistry _personas;
    private readonly TimeProvider _timeProvider;

    public BattleAdvisorService(
        SqliteMemoryStore? sqlite = null,
        FactionPersonaRegistry? personas = null,
        TimeProvider? timeProvider = null)
    {
        _sqlite = sqlite;
        _personas = personas ?? new FactionPersonaRegistry();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<BattleDirectiveResult> HandleBattleEventAsync(
        BattleEventEnvelope battleEvent,
        AiAlignmentRole role,
        IAIProvider provider,
        string modelId,
        bool allowCloudTransmission,
        string? leaderPersonaId,
        string? strategyId,
        VoiceSettings voiceSettings,
        ContentLanguage language,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(battleEvent);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(voiceSettings);

        var en = language == ContentLanguage.En;
        if (battleEvent.IsMultiplayer)
        {
            return RecordAndReturn(battleEvent, role, "ADVISE_ONLY",
                en ? "Battle AI mutations disabled in multiplayer." : "Mutaciones de IA en batalla desactivadas en multijugador.",
                shouldSpeak: false);
        }

        if (provider.Environment == EnvironmentKind.Cloud && !allowCloudTransmission)
        {
            return RecordAndReturn(battleEvent, role, "ADVISE_ONLY",
                en ? "Cloud transmission not authorized." : "Transmisión cloud no autorizada.",
                shouldSpeak: false);
        }

        var soul = _personas.BuildSoulMarkdown(leaderPersonaId, strategyId, language)
                   ?? (en ? $"Act as a Total War field commander for {battleEvent.FactionId}." : $"Actúa como comandante de campo de Total War para {battleEvent.FactionId}.");

        var roleInstruction = role == AiAlignmentRole.Enemy
            ? (en
                ? "ROLE: ENEMY AI COMMANDER. Plan covertly against the human player. MANDATORY LANGUAGE: write 'reply' EXCLUSIVELY in natural English. Reply ONLY with a single raw JSON object (no markdown, no code fences, no asterisks, no hashes, no emojis): {\"directive\":\"HOLD_LINE\",\"reply\":\"1-2 natural spoken sentences.\"}"
                : "ROL: COMANDANTE ENEMIGO (IA). Planifica con sigilo contra el jugador humano. IDIOMA OBLIGATORIO: escribe 'reply' EXCLUSIVAMENTE en español castellano natural (sin palabras en inglés como deployment, rout, flank o player). Responde SOLO con un objeto JSON plano (sin markdown, sin bloques ```, sin asteriscos, sin almohadillas ni emojis): {\"directive\":\"HOLD_LINE\",\"reply\":\"1 o 2 frases habladas naturales en español.\"}")
            : (en
                ? "ROLE: ALLIED CHIEF OF STAFF / COMMANDER. Advise the human player clearly in 1-2 natural spoken sentences. MANDATORY LANGUAGE: write 'reply' EXCLUSIVELY in natural English. Reply ONLY with a single raw JSON object (no markdown, no code fences, no asterisks, no hashes, no emojis): {\"directive\":\"HOLD_LINE\",\"reply\":\"1-2 natural spoken sentences.\"}"
                : "ROL: ESTADO MAYOR / GENERAL ALIADO. Aconseja al jugador humano en 1 o 2 frases habladas naturales. IDIOMA OBLIGATORIO: escribe 'reply' EXCLUSIVAMENTE en español castellano natural (sin palabras en inglés como deployment, rout, flank o player). Responde SOLO con un objeto JSON plano (sin markdown, sin bloques ```, sin asteriscos, sin almohadillas ni emojis): {\"directive\":\"HOLD_LINE\",\"reply\":\"1 o 2 frases habladas naturales en español.\"}");

        var allowedList = string.Join(", ", AllowedDirectives);
        var systemPrompt = string.Join(Environment.NewLine, soul, roleInstruction, $"Allowed directives: {allowedList}");
        var (localizedEvent, localizedSummary) = LocalizeBattleEvent(battleEvent, language);
        var facLabel = LocalizeFactionLabel(battleEvent.FactionId, language);
        var oppLabel = LocalizeFactionLabel(battleEvent.OpponentFactionId, language);
        var userPrompt = en
            ? $"Battle event: {localizedEvent} (t={battleEvent.ElapsedSeconds}s) | {facLabel} vs {oppLabel}\nSituation: {localizedSummary}"
            : $"Evento de batalla: {localizedEvent} (t={battleEvent.ElapsedSeconds}s) | {facLabel} contra {oppLabel}\nSituación: {localizedSummary}";

        string directive = "ADVISE_ONLY";
        string reply;
        var providerFailed = false;
        try
        {
            var resp = await provider.GenerateAsync(new Generation(modelId, userPrompt, 640, systemPrompt), cancellationToken).ConfigureAwait(false);
            (directive, reply) = ParseDirective(resp.Text);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            providerFailed = true;
            reply = SecretRedactor.Redact(ex.Message);
        }

        var shouldSpeak = !providerFailed && VoiceSynthesisService.ShouldSpeak(role, voiceSettings);
        var result = RecordAndReturn(battleEvent, role, directive, reply, shouldSpeak);

        // Connect battle outcome back to campaign memory & inbox!
        if (_sqlite is not null &&
            (battleEvent.EventType.Equals("BattleCompleted", StringComparison.OrdinalIgnoreCase) ||
             battleEvent.EventType.Equals("FactionBattleVictory", StringComparison.OrdinalIgnoreCase) ||
             battleEvent.EventType.Equals("FactionBattleDefeat", StringComparison.OrdinalIgnoreCase)))
        {
            var campId = $"battle-chronicle-{battleEvent.Game.ToString().ToLowerInvariant()}";
            _sqlite.Record(new FactionMemoryEntry(
                campId, battleEvent.Game, battleEvent.FactionId, 1,
                $"[{battleEvent.EventType}] ({role}/{directive}) {reply}",
                _timeProvider.GetUtcNow()));
            _sqlite.SaveInboxMessage(new FactionInboxMessage(
                $"battle-{battleEvent.EventId}",
                battleEvent.Game,
                campId,
                battleEvent.FactionId,
                battleEvent.OpponentFactionId,
                1,
                InboxMessageKind.CourtBriefing,
                en ? $"Battle Chronicle: {battleEvent.EventType}" : $"Crónica de batalla: {battleEvent.EventType}",
                reply,
                InboxStatus.Unread,
                _timeProvider.GetUtcNow()));
        }

        return result;
    }

    public Task<BattleDirectiveResult> IssueStaffOrderAsync(
        GameId game,
        string factionId,
        string opponentFactionId,
        string orderText,
        AiAlignmentRole role,
        IAIProvider provider,
        string modelId,
        bool allowCloudTransmission,
        string? leaderPersonaId,
        string? strategyId,
        VoiceSettings voiceSettings,
        ContentLanguage language,
        CancellationToken cancellationToken)
    {
        var envelope = new BattleEventEnvelope(
            BridgeProtocol.CurrentVersion,
            $"ord-{Guid.NewGuid().ToString("N")[..8]}",
            game,
            "Level3StaffOrder",
            factionId,
            opponentFactionId,
            orderText,
            0,
            false);
        return HandleBattleEventAsync(
            envelope, role, provider, modelId, allowCloudTransmission,
            leaderPersonaId, strategyId, voiceSettings, language, cancellationToken);
    }

    private BattleDirectiveResult RecordAndReturn(
        BattleEventEnvelope ev,
        AiAlignmentRole role,
        string directive,
        string narrative,
        bool shouldSpeak)
    {
        var now = _timeProvider.GetUtcNow();
        var result = new BattleDirectiveResult(
            ev.EventId, role, ev.FactionId, directive, narrative, shouldSpeak, LoggedToDebug: true, now);
        _sqlite?.RecordBattleDebug(ev.Game, result, ev.EventType);
        return result;
    }

    public static (string Directive, string Reply) ParseDirective(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return ("ADVISE_ONLY", string.Empty);
        }

        var trimmed = raw.Trim();
        var start = trimmed.IndexOf('{');
        var end = trimmed.LastIndexOf('}');
        if (start >= 0 && end > start)
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed[start..(end + 1)]);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    var dir = TryGetFirstString(doc.RootElement, "directive", "directiva") ?? "ADVISE_ONLY";
                    var rep = TryGetFirstString(doc.RootElement, "reply", "respuesta", "message", "mensaje", "narrative", "status");
                    var normalizedDir = AllowedDirectives.Contains(dir) ? dir.ToUpperInvariant() : "ADVISE_ONLY";
                    var cleanReply = VoiceSynthesisService.SanitizeForSpeech(rep ?? string.Empty);
                    return (normalizedDir, cleanReply);
                }
            }
            catch (JsonException)
            {
                // Fallback to sanitized prose extraction.
            }
        }

        return ("ADVISE_ONLY", VoiceSynthesisService.SanitizeForSpeech(trimmed));
    }

    public static (string EventLabel, string Summary) LocalizeBattleEvent(BattleEventEnvelope ev, ContentLanguage language)
    {
        if (language == ContentLanguage.En)
        {
            return (ev.EventType, ev.Summary);
        }

        return ev.EventType switch
        {
            "BattleDeploymentPhaseCommenced" => ("Inicio de la fase de despliegue", "Ha comenzado el despliegue. Prepara la formación de batalla."),
            "BattleConflictPhaseCommenced" => ("Comienzo del enfrentamiento principal", "Las líneas entran en combate. El enfrentamiento principal ha comenzado."),
            "BattleUnitRouts" => ("Unidad en desbandada", "Una unidad ha roto filas y huye del campo de batalla."),
            "BattleCommandingUnitRouts" => ("Alerta crítica: general en desbandada", "La unidad del comandante general ha entrado en desbandada."),
            "BattleCommandingShipRouts" => ("Alerta crítica: nave insignia en huida", "La nave insignia del almirante se retira del combate."),
            "BattleFortPlazaCaptureCommenced" => ("Asalto a la plaza del fuerte", "Ha comenzado la captura de la plaza principal del fuerte."),
            "BattleUnitCapturesBuilding" => ("Captura de edificio táctico", "Una unidad ha capturado una torre o edificio clave."),
            "BattleShipCaughtFire" => ("Alerta naval: buque en llamas", "Un barco se ha incendiado en combate naval."),
            "BattleCompleted" => ("Batalla finalizada", "La batalla ha concluido. Prepara una breve crónica de la victoria o derrota."),
            "Level3StaffOrder" => ("Orden directa del Estado Mayor", ev.Summary),
            _ => (ev.EventType, ev.Summary)
        };
    }

    private static string LocalizeFactionLabel(string factionId, ContentLanguage language)
    {
        if (language == ContentLanguage.En)
        {
            return factionId;
        }

        if (string.Equals(factionId, "player", StringComparison.OrdinalIgnoreCase))
        {
            return "tus tropas";
        }

        if (string.Equals(factionId, "enemy", StringComparison.OrdinalIgnoreCase))
        {
            return "el enemigo";
        }

        return factionId;
    }

    private static string? TryGetFirstString(JsonElement obj, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (obj.TryGetProperty(key, out var prop) && prop.ValueKind == JsonValueKind.String)
            {
                var val = prop.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(val))
                {
                    return val;
                }
            }
        }

        return null;
    }
}
