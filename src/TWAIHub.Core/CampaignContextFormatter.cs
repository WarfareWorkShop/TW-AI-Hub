using System.Globalization;
using System.Text;
using TWAIHub.Contracts;

namespace TWAIHub.Core;

// Design pattern inspired by JosipTheorem/total-war-attila-llm-ai (MIT License):
// compact fog-of-war briefing and optional ASCII spatial overview for LLM context.
public static class CampaignContextFormatter
{
    public static string BuildUserPrompt(
        BridgeRequest request,
        IReadOnlyList<string> recentMemories,
        IReadOnlyList<string> effectiveActions)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(recentMemories);
        ArgumentNullException.ThrowIfNull(effectiveActions);

        var sb = new StringBuilder();
        if (request.Language == ContentLanguage.En)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"Game: {request.Game}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Campaign: {request.CampaignId} | Turn: {request.Turn}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Interaction type: {request.Kind}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Player faction: {request.PlayerFaction}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Target faction: {request.TargetFaction}");

            if (!string.IsNullOrWhiteSpace(request.ContextSummary))
            {
                sb.AppendLine();
                sb.AppendLine("Visible state (fog of war):");
                sb.AppendLine(request.ContextSummary.Trim());
            }

            if (!string.IsNullOrWhiteSpace(request.SpatialSummary))
            {
                sb.AppendLine();
                sb.AppendLine("Spatial overview / compact tactical map:");
                sb.AppendLine(request.SpatialSummary.Trim());
            }

            if (recentMemories.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Memory from previous turns:");
                foreach (var mem in recentMemories)
                {
                    sb.AppendLine(CultureInfo.InvariantCulture, $"- {mem}");
                }
            }

            sb.AppendLine();
            sb.AppendLine(CultureInfo.InvariantCulture, $"Allowed actions (use exactly one): {string.Join(", ", effectiveActions)}");
            sb.AppendLine();
            sb.AppendLine("Player message:");
            sb.AppendLine(request.PlayerMessage.Trim());
            sb.AppendLine();
            sb.AppendLine("Respond ONLY in valid JSON with keys: reply (string), action (string), arguments (object).");
        }
        else
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"Juego: {request.Game}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Campaña: {request.CampaignId} | Turno: {request.Turn}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Tipo de interacción: {request.Kind}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Facción del jugador: {request.PlayerFaction}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Facción objetivo: {request.TargetFaction}");

            if (!string.IsNullOrWhiteSpace(request.ContextSummary))
            {
                sb.AppendLine();
                sb.AppendLine("Estado visible (niebla de guerra):");
                sb.AppendLine(request.ContextSummary.Trim());
            }

            if (!string.IsNullOrWhiteSpace(request.SpatialSummary))
            {
                sb.AppendLine();
                sb.AppendLine("Resumen espacial / mapa táctico compacto:");
                sb.AppendLine(request.SpatialSummary.Trim());
            }

            if (recentMemories.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Memoria de turnos anteriores:");
                foreach (var mem in recentMemories)
                {
                    sb.AppendLine(CultureInfo.InvariantCulture, $"- {mem}");
                }
            }

            sb.AppendLine();
            sb.AppendLine(CultureInfo.InvariantCulture, $"Acciones permitidas (usa exactamente una): {string.Join(", ", effectiveActions)}");
            sb.AppendLine();
            sb.AppendLine("Mensaje del jugador:");
            sb.AppendLine(request.PlayerMessage.Trim());
            sb.AppendLine();
            sb.AppendLine("Responde ÚNICAMENTE en JSON válido con las claves: reply (string), action (string), arguments (object).");
        }

        return sb.ToString();
    }
}
