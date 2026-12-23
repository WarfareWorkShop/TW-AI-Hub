using System.Text.RegularExpressions;
using TWAIHub.Contracts;

namespace TWAIHub.Core;

// Design pattern attributed to JosipTheorem/total-war-attila-llm-ai (MIT License):
// synthesizes a compact fog-of-war SpatialSnapshot from live campaign request metadata
// when the game adapter does not emit explicit coordinates yet (e.g. Rome II Lua bridge).
public static partial class SpatialContextExtractor
{
    [GeneratedRegex(@"regions\s*=\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RegionsRegex();

    [GeneratedRegex(@"regiones\s*=\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RegionesRegex();

    public static SpatialSnapshot BuildFromRequest(BridgeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var regionCount = ExtractRegionCount(request.ContextSummary);
        var nodes = new List<SpatialNode>
        {
            new("player-cap", "Capital", 2, 2, request.PlayerFaction, "capital", true),
            new("player-army", "Field Army", 4, 2, request.PlayerFaction, "army", true)
        };

        var extraOwn = Math.Clamp(regionCount - 1, 0, 4);
        for (var i = 0; i < extraOwn; i++)
        {
            nodes.Add(new SpatialNode(
                $"player-reg-{i + 1}",
                $"Region {i + 2}",
                1 + i,
                3 + (i % 2),
                request.PlayerFaction,
                i == 0 ? "port" : "settlement",
                true));
        }

        if (!string.Equals(request.PlayerFaction, request.TargetFaction, StringComparison.OrdinalIgnoreCase))
        {
            nodes.Add(new SpatialNode("target-border", request.TargetFaction, 9, 2, request.TargetFaction, "settlement", true));
            nodes.Add(new SpatialNode("target-capital", "Seat (fog)", 12, 4, request.TargetFaction, "capital", false));
        }

        return new SpatialSnapshot(request.Game, request.CampaignId, request.PlayerFaction, 14, 6, nodes);
    }

    private static int ExtractRegionCount(string? contextSummary)
    {
        if (string.IsNullOrWhiteSpace(contextSummary))
        {
            return 1;
        }

        var match = RegionsRegex().Match(contextSummary);
        if (!match.Success)
        {
            match = RegionesRegex().Match(contextSummary);
        }

        if (match.Success && int.TryParse(match.Groups[1].Value, out var count))
        {
            return Math.Clamp(count, 1, 50);
        }

        return 1;
    }
}
