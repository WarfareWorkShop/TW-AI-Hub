using System.Diagnostics;
using TWAIHub.Contracts;

namespace TWAIHub.Adapters;

public sealed record LaunchResult(bool Started, string Method, string Detail);

// Launches installed Total War games safely via Steam AppId URI or local executable without modifying game files.
public static class GameLauncher
{
    private static readonly Dictionary<GameId, (int SteamAppId, string[] Executables)> Specs = new()
    {
        [GameId.Warhammer3] = (1142710, ["Warhammer3.exe"]),
        [GameId.Rome2] = (214950, ["Rome2.exe"]),
        [GameId.Shogun2] = (34330, ["Shogun2.exe"]),
        [GameId.Attila] = (325610, ["Attila.exe"]),
        [GameId.ThreeKingdoms] = (779340, ["Three_Kingdoms.exe"]),
        [GameId.TroyPharaoh] = (2951630, ["Pharaoh.exe", "Troy.exe"])
    };

    public static int? GetSteamAppId(GameId game) =>
        Specs.TryGetValue(game, out var spec) ? spec.SteamAppId : null;

    public static string? FindExecutablePath(GameId game, string? installPath)
    {
        if (string.IsNullOrWhiteSpace(installPath) || !Specs.TryGetValue(game, out var spec))
        {
            return null;
        }

        foreach (var exe in spec.Executables)
        {
            var candidate = Path.Combine(installPath, exe);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    public static bool IsGameRunning(GameId game)
    {
        if (!Specs.TryGetValue(game, out var spec))
        {
            return false;
        }

        foreach (var exe in spec.Executables)
        {
            var processName = Path.GetFileNameWithoutExtension(exe);
            if (Process.GetProcessesByName(processName).Length > 0)
            {
                return true;
            }
        }

        return false;
    }

    public static LaunchResult Launch(GameId game, ContentLanguage language, bool preferSteamUri = true)
    {
        var en = language == ContentLanguage.En;
        var detected = GameInstallationDetector.DetectLocalSteamGames().FirstOrDefault(g => g.Game == game);
        if (detected is null)
        {
            return new LaunchResult(
                false,
                "none",
                en ? $"Installation not found for {game}." : $"No se encontró la instalación de {game}.");
        }

        if (IsGameRunning(game))
        {
            return new LaunchResult(
                false,
                "already-running",
                en ? $"{detected.DisplayName} is already running." : $"{detected.DisplayName} ya está en ejecución.");
        }

        if (preferSteamUri && GetSteamAppId(game) is int appId)
        {
            var uri = $"steam://rungameid/{appId}";
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
            return new LaunchResult(
                true,
                "steam-uri",
                en ? $"Launched {detected.DisplayName} via Steam ({uri})." : $"Iniciando {detected.DisplayName} vía Steam ({uri}).");
        }

        var exePath = FindExecutablePath(game, detected.InstallPath);
        if (exePath is null)
        {
            return new LaunchResult(
                false,
                "missing-exe",
                en ? $"Executable not found inside {detected.InstallPath}." : $"No se encontró el ejecutable en {detected.InstallPath}.");
        }

        Process.Start(new ProcessStartInfo(exePath)
        {
            WorkingDirectory = detected.InstallPath,
            UseShellExecute = true
        });
        return new LaunchResult(
            true,
            "exe",
            en ? $"Launched {exePath}." : $"Iniciando {exePath}.");
    }
}
