using System.Text;
using System.Text.Json;
using TWAIHub.Contracts;
using TWAIHub.Core;

namespace TWAIHub.Adapters;

public abstract class TotalWarAdapterBase : IGameAdapter
{
    public abstract GameId Game { get; }
    public abstract GameCapabilities Capabilities { get; }

    public virtual string BuildSystemPrompt(
        BridgeRequest request,
        IReadOnlyList<string> recentMemories,
        string? factionPersona)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Language == ContentLanguage.En)
        {
            var enPersona = string.IsNullOrWhiteSpace(factionPersona)
                ? $"Act as the leader or chancellor of faction '{request.TargetFaction}' in {Capabilities.DisplayName}."
                : factionPersona.Trim();

            return string.Join(
                Environment.NewLine,
                enPersona,
                "Reply in English. MANDATORY LANGUAGE: write 'reply' EXCLUSIVELY in natural English (never mix languages). Stay faithful to the game's historical or lore setting and respect fog of war.",
                "Do not invent treaties or mechanics outside the allowed actions.",
                "Return ONLY a single raw JSON object (no markdown, no code fences, no asterisks, no emojis) with keys: reply, action, arguments.",
                "If no engine action applies, use \"action\": \"none\" and \"arguments\": {}.");
        }

        var persona = string.IsNullOrWhiteSpace(factionPersona)
            ? $"Actúa como el líder o canciller de la facción '{request.TargetFaction}' en {Capabilities.DisplayName}."
            : factionPersona.Trim();

        return string.Join(
            Environment.NewLine,
            persona,
            "Responde en español. IDIOMA OBLIGATORIO: escribe 'reply' EXCLUSIVAMENTE en español castellano natural (sin mezclar inglés). Mantén la coherencia histórica o de trasfondo del juego y ten en cuenta la niebla de guerra.",
            "No inventes tratados ni mecánicas fuera de las acciones permitidas.",
            "Devuelve únicamente un objeto JSON plano válido (sin markdown, sin bloques ```, sin asteriscos ni emojis) con las claves: reply, action, arguments.",
            "Si no procede ninguna acción de motor, usa \"action\": \"none\" y \"arguments\": {}.");
    }

    public virtual bool IsActionAllowed(BridgeRequest request, string action)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(action) ||
            string.Equals(action, BridgeProtocol.NoAction, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!Capabilities.SupportsInGameActionProposals)
        {
            return false;
        }

        if (!Capabilities.SupportedActions.Contains(action))
        {
            return false;
        }

        return request.AllowedActions is not null &&
               request.AllowedActions.Contains(action, StringComparer.OrdinalIgnoreCase);
    }

    public virtual BridgeResponse ValidateAndFormat(BridgeRequest request, BridgeResponse response)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(response);

        if (response.Status != BridgeStatus.Ok)
        {
            return response;
        }

        if (!IsActionAllowed(request, response.ProposedAction))
        {
            var safeArgs = "{}";
            return response with
            {
                ProposedAction = BridgeProtocol.NoAction,
                ProposedActionArgumentsJson = safeArgs,
                ProposedActionDigest = ProposalIntegrity.Fingerprint(safeArgs).Sha256Hex
            };
        }

        return response;
    }
}

public sealed class Warhammer3Adapter : TotalWarAdapterBase
{
    private static readonly GameCapabilities Caps = new(
        GameId.Warhammer3,
        "Total War: Warhammer III",
        "Warscape 64-bit / Lua 5.1",
        SupportsCampaignEvents: true,
        SupportsDiplomacyReply: true,
        SupportsInGameActionProposals: true,
        SupportsSpatialSummary: true,
        SupportedActions: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            BridgeProtocol.NoAction,
            "propose_trade",
            "propose_peace",
            "propose_non_aggression",
            "propose_alliance",
            "propose_vassal",
            "declare_war",
            "send_gift",
            "propose_region_trade"
        },
        "Prioridad 1. Piloto principal mediante pack Lua + buzón local. Pendiente de validación dentro del juego.");

    public override GameId Game => GameId.Warhammer3;
    public override GameCapabilities Capabilities => Caps;
}

public sealed class Rome2Adapter : TotalWarAdapterBase
{
    private static readonly GameCapabilities Caps = new(
        GameId.Rome2,
        "Total War: Rome II",
        "Warscape 32-bit / episodicscripting Lua",
        SupportsCampaignEvents: true,
        SupportsDiplomacyReply: true,
        SupportsInGameActionProposals: true,
        SupportsSpatialSummary: true,
        SupportedActions: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            BridgeProtocol.NoAction,
            "propose_trade",
            "propose_peace",
            "propose_non_aggression",
            "propose_alliance",
            "declare_war",
            "send_gift"
        },
        "Prioridad 2. Integración por episodicscripting + log/extender externo (sin copiar código GPL-3.0). Pendiente de prueba en juego.");

    public override GameId Game => GameId.Rome2;
    public override GameCapabilities Capabilities => Caps;
}

public sealed class Shogun2Adapter : TotalWarAdapterBase
{
    private static readonly GameCapabilities Caps = new(
        GameId.Shogun2,
        "Total War: Shogun 2",
        "Warscape 32-bit (transición)",
        SupportsCampaignEvents: true,
        SupportsDiplomacyReply: true,
        SupportsInGameActionProposals: false,
        SupportsSpatialSummary: false,
        SupportedActions: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            BridgeProtocol.NoAction
        },
        "Prioridad 3. Alcance realista: consejero estratégico, crónica narrativa y diplomacia asistida (sin acciones autónomas profundas).");

    public override GameId Game => GameId.Shogun2;
    public override GameCapabilities Capabilities => Caps;
}

public sealed class AttilaAdapter : TotalWarAdapterBase
{
    private static readonly GameCapabilities Caps = new(
        GameId.Attila,
        "Total War: Attila",
        "Warscape 32-bit / TWASE (MIT)",
        SupportsCampaignEvents: true,
        SupportsDiplomacyReply: true,
        SupportsInGameActionProposals: true,
        SupportsSpatialSummary: true,
        SupportedActions: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            BridgeProtocol.NoAction,
            "propose_trade",
            "propose_peace",
            "propose_non_aggression",
            "propose_alliance",
            "propose_vassal",
            "declare_war",
            "send_gift"
        },
        "Fase 5. Integración técnica alta vía TWASE (MIT) y patrones de JosipTheorem/total-war-attila-llm-ai (MIT). Pendiente de prueba en juego.");

    public override GameId Game => GameId.Attila;
    public override GameCapabilities Capabilities => Caps;
}

public sealed class ThreeKingdomsAdapter : TotalWarAdapterBase
{
    private static readonly GameCapabilities Caps = new(
        GameId.ThreeKingdoms,
        "Total War: Three Kingdoms",
        "Warscape 64-bit / Lua 5.1",
        SupportsCampaignEvents: true,
        SupportsDiplomacyReply: true,
        SupportsInGameActionProposals: true,
        SupportsSpatialSummary: true,
        SupportedActions: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            BridgeProtocol.NoAction,
            "propose_trade",
            "propose_peace",
            "propose_non_aggression",
            "propose_alliance",
            "propose_vassal",
            "declare_war",
            "send_gift",
            "propose_region_trade"
        },
        "Fase 5. Excelente encaje narrativo y diplomático en motor 64-bit. Pendiente de prueba en juego.");

    public override GameId Game => GameId.ThreeKingdoms;
    public override GameCapabilities Capabilities => Caps;
}

public sealed class TroyPharaohAdapter : TotalWarAdapterBase
{
    private static readonly GameCapabilities Caps = new(
        GameId.TroyPharaoh,
        "Total War: Troy / Pharaoh",
        "Warscape 64-bit / Lua 5.1",
        SupportsCampaignEvents: true,
        SupportsDiplomacyReply: true,
        SupportsInGameActionProposals: true,
        SupportsSpatialSummary: true,
        SupportedActions: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            BridgeProtocol.NoAction,
            "propose_trade",
            "propose_peace",
            "propose_non_aggression",
            "propose_alliance",
            "declare_war",
            "send_gift",
            "propose_region_trade"
        },
        "Fase 5. Motor moderno 64-bit compatible con el mismo puente Lua. Pendiente de prueba en juego.");

    public override GameId Game => GameId.TroyPharaoh;
    public override GameCapabilities Capabilities => Caps;
}

public static class DefaultAdapters
{
    public static IReadOnlyList<IGameAdapter> All { get; } =
    [
        new Warhammer3Adapter(),
        new Rome2Adapter(),
        new Shogun2Adapter(),
        new AttilaAdapter(),
        new ThreeKingdomsAdapter(),
        new TroyPharaohAdapter()
    ];
}
