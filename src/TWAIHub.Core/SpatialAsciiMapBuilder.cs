using System.Globalization;
using System.Text;
using TWAIHub.Contracts;

namespace TWAIHub.Core;

// Design pattern attributed to JosipTheorem/total-war-attila-llm-ai (MIT License):
// compact fog-of-war ASCII tactical/strategic grid for spatial LLM awareness.
public static class SpatialAsciiMapBuilder
{
    public static string Render(SpatialSnapshot snapshot, ContentLanguage language = ContentLanguage.Es)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var w = Math.Clamp(snapshot.Width, 6, 32);
        var h = Math.Clamp(snapshot.Height, 4, 16);

        var grid = new char[h, w];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                grid[y, x] = '.';
            }
        }

        var visibleNodes = new List<SpatialNode>();
        var hiddenCount = 0;
        foreach (var node in snapshot.Nodes)
        {
            if (!node.Visible)
            {
                hiddenCount++;
                continue;
            }

            if (node.X < 0 || node.X >= w || node.Y < 0 || node.Y >= h)
            {
                continue;
            }

            var isOwn = string.Equals(node.OwnerFaction, snapshot.ViewerFaction, StringComparison.OrdinalIgnoreCase);
            var ch = (node.Kind.ToLowerInvariant(), isOwn) switch
            {
                ("capital", true) => 'C',
                ("capital", false) => 'c',
                ("settlement", true) => 'S',
                ("settlement", false) => 's',
                ("army", true) => 'A',
                ("army", false) => 'e',
                ("port", true) => 'P',
                ("port", false) => 'p',
                _ => isOwn ? 'O' : 'x'
            };

            grid[node.Y, node.X] = ch;
            visibleNodes.Add(node);
        }

        var sb = new StringBuilder();
        var en = language == ContentLanguage.En;
        var header = en
            ? string.Format(CultureInfo.InvariantCulture, "[ASCII Map {0}x{1} | Viewer: {2} | Fog-hidden: {3}]", w, h, snapshot.ViewerFaction, hiddenCount)
            : string.Format(CultureInfo.InvariantCulture, "[Mapa ASCII {0}x{1} | Visión: {2} | Ocultos por niebla: {3}]", w, h, snapshot.ViewerFaction, hiddenCount);
        sb.AppendLine(header);

        sb.Append('+');
        sb.Append('-', w);
        sb.AppendLine("+");

        for (var y = 0; y < h; y++)
        {
            sb.Append('|');
            for (var x = 0; x < w; x++)
            {
                sb.Append(grid[y, x]);
            }

            sb.AppendLine("|");
        }

        sb.Append('+');
        sb.Append('-', w);
        sb.AppendLine("+");

        sb.AppendLine(en
            ? "Legend: C/S/A/P=own capital/settlement/army/port | c/s/e/p=foreign | .=empty/fog"
            : "Leyenda: C/S/A/P=capital/asentamiento/ejército/puerto propio | c/s/e/p=ajeno | .=vacío/niebla");

        if (visibleNodes.Count > 0)
        {
            foreach (var n in visibleNodes.Take(12))
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"  ({n.X},{n.Y}) {n.Label} [{n.Kind}] — {n.OwnerFaction}");
            }
        }

        return sb.ToString().TrimEnd();
    }
}
