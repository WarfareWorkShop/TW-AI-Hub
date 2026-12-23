using TWAIHub.Contracts;

namespace TWAIHub.Core;

// Clean-room implementation of proactive faction inbox, court briefings, rumors,
// and diplomatic promise tracking (no closed-source code copied or inspected).
public sealed class DiplomacyNarrativeService
{
    public static IReadOnlyList<DiplomaticPromise> EvaluateBreachesOnWar(
        IEnumerable<DiplomaticPromise> activePromises,
        string aggressorFaction,
        string defenderFaction,
        int turn)
    {
        ArgumentNullException.ThrowIfNull(activePromises);
        var broken = new List<DiplomaticPromise>();

        foreach (var p in activePromises)
        {
            if (p.Status != PromiseStatus.Active)
            {
                continue;
            }

            var matchesPair =
                (Eq(p.FromFaction, aggressorFaction) && Eq(p.ToFaction, defenderFaction)) ||
                (Eq(p.FromFaction, defenderFaction) && Eq(p.ToFaction, aggressorFaction));

            if (!matchesPair)
            {
                continue;
            }

            if (p.Kind is PromiseKind.Peace or PromiseKind.NonAggression or PromiseKind.Alliance or PromiseKind.Trade or PromiseKind.MutualDefense)
            {
                broken.Add(p with { Status = PromiseStatus.Broken, UpdatedUtc = DateTimeOffset.UtcNow });
            }
        }

        _ = turn;
        return broken;
    }

    public static IReadOnlyList<DiplomaticPromise> EvaluateExpirations(
        IEnumerable<DiplomaticPromise> activePromises,
        int currentTurn)
    {
        ArgumentNullException.ThrowIfNull(activePromises);
        return activePromises
            .Where(p => p.Status == PromiseStatus.Active && p.ExpiresTurn <= currentTurn)
            .Select(p => p with { Status = PromiseStatus.Fulfilled, UpdatedUtc = DateTimeOffset.UtcNow })
            .ToList();
    }

    public static FactionInboxMessage CreateProactiveDispatch(
        BridgeRequest eventRequest,
        string? aiReplyText,
        IReadOnlyList<DiplomaticPromise> brokenPromises,
        ContentLanguage language,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(eventRequest);
        var en = language == ContentLanguage.En;

        InboxMessageKind kind;
        string subject;
        string defaultBody;

        if (brokenPromises.Count > 0)
        {
            kind = InboxMessageKind.Warning;
            subject = en
                ? $"[Turn {eventRequest.Turn}] Oath Broken by {eventRequest.PlayerFaction}!"
                : $"[Turno {eventRequest.Turn}] ¡Juramento roto por {eventRequest.PlayerFaction}!";
            defaultBody = en
                ? $"Our scribes record {brokenPromises.Count} broken agreement(s). Your reputation shall suffer."
                : $"Nuestros escribas registran {brokenPromises.Count} acuerdo(s) roto(s). Vuestra palabra queda manchada.";
        }
        else if (eventRequest.Kind == BridgeRequestKind.CampaignBriefing)
        {
            kind = InboxMessageKind.CourtBriefing;
            subject = en
                ? $"[Turn {eventRequest.Turn}] Court Briefing — {eventRequest.PlayerFaction}"
                : $"[Turno {eventRequest.Turn}] Informe de Corte — {eventRequest.PlayerFaction}";
            defaultBody = eventRequest.ContextSummary ?? (en ? "No unusual reports." : "Sin novedades destacables.");
        }
        else if (eventRequest.ContextSummary?.Contains("War declared", StringComparison.OrdinalIgnoreCase) == true ||
                 eventRequest.ContextSummary?.Contains("Guerra declarada", StringComparison.OrdinalIgnoreCase) == true)
        {
            kind = InboxMessageKind.Warning;
            subject = en
                ? $"[Turn {eventRequest.Turn}] Declaration of War: {eventRequest.PlayerFaction} vs {eventRequest.TargetFaction}"
                : $"[Turno {eventRequest.Turn}] Declaración de guerra: {eventRequest.PlayerFaction} contra {eventRequest.TargetFaction}";
            defaultBody = eventRequest.ContextSummary;
        }
        else
        {
            kind = InboxMessageKind.Letter;
            subject = en
                ? $"[Turn {eventRequest.Turn}] Dispatch from {eventRequest.TargetFaction}"
                : $"[Turno {eventRequest.Turn}] Despacho de {eventRequest.TargetFaction}";
            defaultBody = eventRequest.ContextSummary ?? eventRequest.PlayerMessage;
        }

        var body = string.IsNullOrWhiteSpace(aiReplyText) ? defaultBody : aiReplyText.Trim();
        return new FactionInboxMessage(
            $"inbox-{eventRequest.MessageId}-{Guid.NewGuid().ToString("N")[..6]}",
            eventRequest.Game,
            eventRequest.CampaignId,
            eventRequest.TargetFaction,
            eventRequest.PlayerFaction,
            eventRequest.Turn,
            kind,
            subject,
            body,
            InboxStatus.Unread,
            nowUtc);
    }

    public static string FormatPromisesForPrompt(IReadOnlyList<DiplomaticPromise> promises, ContentLanguage language)
    {
        if (promises.Count == 0)
        {
            return string.Empty;
        }

        var en = language == ContentLanguage.En;
        var header = en ? "Tracked diplomatic promises:" : "Promesas diplomáticas registradas:";
        var lines = promises.Take(8).Select(p => en
            ? $"- [{p.Status}] {p.Kind} ({p.FromFaction} -> {p.ToFaction}, T{p.PromisedTurn}-T{p.ExpiresTurn}): {p.Summary}"
            : $"- [{p.Status}] {p.Kind} ({p.FromFaction} -> {p.ToFaction}, T{p.PromisedTurn}-T{p.ExpiresTurn}): {p.Summary}");
        return $"{header}\n{string.Join('\n', lines)}";
    }

    private static bool Eq(string a, string b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
