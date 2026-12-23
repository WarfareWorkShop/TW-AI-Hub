using TWAIHub.Contracts;

namespace TWAIHub.Adapters;

public sealed record DetectedOverhaul(
    string Id,
    string Name,
    string SourcePath,
    bool CompatibleWithCampaign,
    bool CompatibleWithBattleLevel1,
    bool CompatibleWithBattleLevel2,
    string AdviceEs,
    string AdviceEn);

// Detects major Total War: Rome II overhaul mods (DeI, Para Bellum, Radious, Wars of the Gods, 1100 AD, TWAI)
// in data\ and Steam Workshop\content\214950 so TWAIHub.Studio can give accurate load-order & Level 2 advice.
public static class Rome2OverhaulDetector
{
    private sealed record OverhaulSignature(
        string Id,
        string Name,
        string[] Patterns,
        bool L2Safe,
        string AdviceEs,
        string AdviceEn);

    private static readonly OverhaulSignature[] KnownOverhauls =
    [
        new(
            "dei",
            "Divide et Impera (DeI)",
            ["divide_et_impera", "dei_part", "@dei"],
            L2Safe: true,
            "100 % compatible. Coloca twai_rome2.pack POR ENCIMA de las partes de DeI en el Gestor de Mods. Cero tablas DB ni scripts de campaña modificados.",
            "100% compatible. Place twai_rome2.pack ABOVE DeI parts in the Mod Manager. Zero DB tables or campaign scripts overwritten."),
        new(
            "parabellum",
            "Para Bellum",
            ["para_bellum", "parabellum"],
            L2Safe: true,
            "100 % compatible. Coloca twai_rome2.pack por encima de Para Bellum en el orden de carga.",
            "100% compatible. Place twai_rome2.pack above Para Bellum in load order."),
        new(
            "radious",
            "Radious Total War",
            ["radious_total_war", "radious_rome2", "radious_"],
            L2Safe: true,
            "100 % compatible. Sin conflictos de tablas ni scripts; coloca twai_rome2.pack arriba en el Gestor de Mods.",
            "100% compatible. Zero DB or script conflicts; place twai_rome2.pack near the top of the Mod Manager."),
        new(
            "wotg",
            "Wars of the Gods (Ancient Wars)",
            ["wars_of_the_gods", "wotg_"],
            L2Safe: true,
            "100 % compatible. Coloca twai_rome2.pack por encima de Wars of the Gods.",
            "100% compatible. Place twai_rome2.pack above Wars of the Gods."),
        new(
            "1100ad",
            "1100 AD / Medieval Overhaul",
            ["1100_ad", "1100ad", "medieval_1100"],
            L2Safe: true,
            "Compatible en campaña y batallas. Las facciones personalizadas del overhaul usan automáticamente la estrategia general elegida.",
            "Compatible in campaign and battles. Custom overhaul factions automatically use your chosen general strategy."),
        new(
            "twai_battle",
            "TWAI — Battle AI Engine Overhaul",
            ["twai_battle", "twai_rome2_battle", "twai_pack", "@twai"],
            L2Safe: false,
            "Compatible en Campaña + Nivel 1/3. DESACTIVA el checkbox 'Control Táctico Batalla N2 (VM Real)' en TW-AI-Hub para que TWAI gestione la micro de unidades sin conflictos.",
            "Compatible for Campaign + Level 1/3. UNCHECK 'Battle Tactical Control L2 (Live VM)' in TW-AI-Hub so TWAI handles unit micro without fighting over orders.")
    ];

    public static IReadOnlyList<DetectedOverhaul> Detect(string rome2InstallPath)
    {
        if (string.IsNullOrWhiteSpace(rome2InstallPath) || !Directory.Exists(rome2InstallPath))
        {
            return [];
        }

        var candidateFiles = new List<string>();
        var dataDir = Path.Combine(rome2InstallPath, "data");
        if (Directory.Exists(dataDir))
        {
            candidateFiles.AddRange(Directory.EnumerateFiles(dataDir, "*.pack", SearchOption.TopDirectoryOnly));
        }

        // Also scan Steam Workshop folder for AppId 214950 (sibling steamapps\workshop\content\214950).
        try
        {
            var commonDir = Directory.GetParent(rome2InstallPath);
            var steamAppsDir = commonDir?.Parent;
            if (steamAppsDir is not null)
            {
                var workshopDir = Path.Combine(steamAppsDir.FullName, "workshop", "content", "214950");
                if (Directory.Exists(workshopDir))
                {
                    candidateFiles.AddRange(Directory.EnumerateFiles(workshopDir, "*.pack", SearchOption.AllDirectories));
                }
            }
        }
        catch (IOException)
        {
            // Ignore unreadable workshop folders.
        }
        catch (UnauthorizedAccessException)
        {
            // Ignore inaccessible workshop folders.
        }

        return DetectFromPackPaths(candidateFiles);
    }

    public static IReadOnlyList<DetectedOverhaul> DetectFromPackPaths(IEnumerable<string> packPaths)
    {
        var results = new List<DetectedOverhaul>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in packPaths)
        {
            var fileName = Path.GetFileName(path);
            if (string.IsNullOrWhiteSpace(fileName) ||
                fileName.Equals(Rome2ModInstaller.PackFileName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var sig in KnownOverhauls)
            {
                if (seen.Contains(sig.Id))
                {
                    continue;
                }

                if (sig.Patterns.Any(p => fileName.Contains(p, StringComparison.OrdinalIgnoreCase)))
                {
                    seen.Add(sig.Id);
                    results.Add(new DetectedOverhaul(
                        sig.Id,
                        sig.Name,
                        path,
                        CompatibleWithCampaign: true,
                        CompatibleWithBattleLevel1: true,
                        CompatibleWithBattleLevel2: sig.L2Safe,
                        sig.AdviceEs,
                        sig.AdviceEn));
                }
            }
        }

        return results;
    }

    public static string FormatReport(IReadOnlyList<DetectedOverhaul> detected, ContentLanguage language)
    {
        var en = language == ContentLanguage.En;
        if (detected.Count == 0)
        {
            return en
                ? "Overhauls detected: none (vanilla / standard Rome II). twai_rome2.pack has 0 DB overrides and 0 campaign script overrides."
                : "Overhauls detectados: ninguno (Rome II estándar). twai_rome2.pack tiene 0 tablas DB y 0 sobrescrituras de scripts de campaña.";
        }

        var lines = new List<string>
        {
            en ? $"Detected Rome II overhauls ({detected.Count}):" : $"Overhauls de Rome II detectados ({detected.Count}):"
        };
        foreach (var ov in detected)
        {
            var l2 = ov.CompatibleWithBattleLevel2 ? "L2=OK" : "L2=DISABLE_IN_HUB";
            lines.Add($"  • {ov.Name} [{l2}]: {(en ? ov.AdviceEn : ov.AdviceEs)}");
        }
        return string.Join(Environment.NewLine, lines);
    }
}
