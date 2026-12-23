using System.Text.RegularExpressions;
using TWAIHub.Contracts;

namespace TWAIHub.Adapters;

// Read-only Steam library & Total War installation detector. Never writes to Steam folders.
public static partial class GameInstallationDetector
{
    private static readonly (GameId Game, string DisplayName, string[] FolderNames, string[] Executables)[] KnownGames =
    [
        (GameId.Warhammer3, "Total War: Warhammer III", ["Total War WARHAMMER III"], ["Warhammer3.exe"]),
        (GameId.Rome2, "Total War: Rome II", ["Total War Rome II"], ["Rome2.exe"]),
        (GameId.Shogun2, "Total War: Shogun 2", ["Total War SHOGUN 2"], ["Shogun2.exe"]),
        (GameId.Attila, "Total War: Attila", ["Total War Attila"], ["Attila.exe"]),
        (GameId.ThreeKingdoms, "Total War: Three Kingdoms", ["Total War THREE KINGDOMS"], ["Three_Kingdoms.exe"]),
        (GameId.TroyPharaoh, "Total War: Troy / Pharaoh", ["Total War PHARAOH", "Total War PHARAOH DYNASTIES", "A Total War Saga TROY"], ["Pharaoh.exe", "Troy.exe"])
    ];

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex VdfPathRegex();

    public static IReadOnlyList<DetectedGame> DetectFromLibraries(
        IEnumerable<string> steamLibraryRoots,
        IReadOnlyDictionary<GameId, string>? manualOverrides = null)
    {
        ArgumentNullException.ThrowIfNull(steamLibraryRoots);
        var results = new List<DetectedGame>();
        var seen = new HashSet<GameId>();

        if (manualOverrides is not null)
        {
            foreach (var (game, path) in manualOverrides)
            {
                if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
                {
                    continue;
                }

                var spec = KnownGames.FirstOrDefault(k => k.Game == game);
                if (spec.DisplayName is null)
                {
                    continue;
                }

                var hasExe = spec.Executables.Any(e => File.Exists(Path.Combine(path, e)));
                results.Add(new DetectedGame(game, spec.DisplayName, Path.GetFullPath(path), "manual", hasExe));
                seen.Add(game);
            }
        }

        foreach (var rawRoot in steamLibraryRoots)
        {
            if (string.IsNullOrWhiteSpace(rawRoot))
            {
                continue;
            }

            var common = Path.Combine(rawRoot, "steamapps", "common");
            if (!Directory.Exists(common))
            {
                continue;
            }

            foreach (var spec in KnownGames)
            {
                if (seen.Contains(spec.Game))
                {
                    continue;
                }

                foreach (var folder in spec.FolderNames)
                {
                    var candidate = Path.Combine(common, folder);
                    if (!Directory.Exists(candidate))
                    {
                        continue;
                    }

                    var hasExe = spec.Executables.Any(e => File.Exists(Path.Combine(candidate, e)));
                    results.Add(new DetectedGame(spec.Game, spec.DisplayName, Path.GetFullPath(candidate), "steam-auto", hasExe));
                    seen.Add(spec.Game);
                    break;
                }
            }
        }

        return results;
    }

    public static IReadOnlyList<string> ParseLibraryFoldersVdf(string vdfContent)
    {
        if (string.IsNullOrWhiteSpace(vdfContent))
        {
            return [];
        }

        var list = new List<string>();
        foreach (Match match in VdfPathRegex().Matches(vdfContent))
        {
            var raw = match.Groups[1].Value.Replace(@"\\", @"\", StringComparison.Ordinal);
            if (!string.IsNullOrWhiteSpace(raw) && !list.Contains(raw, StringComparer.OrdinalIgnoreCase))
            {
                list.Add(raw);
            }
        }

        return list;
    }

    public static IReadOnlyList<DetectedGame> DetectLocalSteamGames(IReadOnlyDictionary<GameId, string>? manualOverrides = null)
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed))
        {
            var direct = Path.Combine(drive.RootDirectory.FullName, "SteamLibrary");
            if (Directory.Exists(direct))
            {
                roots.Add(direct);
            }

            var prog86 = Path.Combine(drive.RootDirectory.FullName, "Program Files (x86)", "Steam");
            if (Directory.Exists(prog86))
            {
                roots.Add(prog86);
                AddFromVdf(roots, Path.Combine(prog86, "steamapps", "libraryfolders.vdf"));
            }
        }

        return DetectFromLibraries(roots, manualOverrides);
    }

    private static void AddFromVdf(HashSet<string> roots, string vdfPath)
    {
        if (!File.Exists(vdfPath))
        {
            return;
        }

        try
        {
            var content = File.ReadAllText(vdfPath);
            foreach (var path in ParseLibraryFoldersVdf(content))
            {
                roots.Add(path);
            }
        }
        catch (IOException)
        {
            // Ignore unreadable VDF files.
        }
    }
}
