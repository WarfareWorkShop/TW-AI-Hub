using System.Diagnostics;
using System.Text;
using System.Text.Json;
using TWAIHub.Core;

namespace TWAIHub.Adapters;

public sealed record Rome2BackupManifest(
    string PackFileName,
    string DataDirectory,
    string ScriptsDirectory,
    bool UserScriptExisted,
    string? OriginalUserScriptBase64,
    string? OriginalUserScriptSha256,
    string InstalledPackSha256,
    DateTimeOffset InstalledUtc);

// Builds, verifies, installs, and cleanly uninstalls the TW-AI-Hub Rome II PFH4 mod pack.
// Refuses to touch anything while Rome2.exe is running and always backs up user.script.txt first.
public static class Rome2ModInstaller
{
    public const string PackFileName = "twai_rome2.pack";
    private const string ModDirective = "mod \"twai_rome2.pack\";";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static bool IsRome2Running() =>
        Process.GetProcessesByName("Rome2").Length > 0;

    public static void BuildPack(string rome2TemplateDirectory, string outputPackPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rome2TemplateDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPackPath);

        var headerPath = Path.Combine(rome2TemplateDirectory, "campaign_script_header.lua");
        var allScriptedPath = Path.Combine(rome2TemplateDirectory, "all_scripted.lua");
        var bridgePath = Path.Combine(rome2TemplateDirectory, "twai_rome2_bridge.lua");
        if (!File.Exists(headerPath))
        {
            throw new FileNotFoundException("Falta campaign_script_header.lua en la plantilla de Rome II.", headerPath);
        }

        if (!File.Exists(bridgePath))
        {
            throw new FileNotFoundException("Falta twai_rome2_bridge.lua en la plantilla de Rome II.", bridgePath);
        }

        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["lua_scripts\\campaign_script_header.lua"] = File.ReadAllBytes(headerPath),
            ["lua_scripts\\twai_rome2_bridge.lua"] = File.ReadAllBytes(bridgePath)
        };

        if (File.Exists(allScriptedPath))
        {
            files["lua_scripts\\all_scripted.lua"] = File.ReadAllBytes(allScriptedPath);
        }

        var battleHeaderPath = Path.Combine(rome2TemplateDirectory, "battle_script_header.lua");
        if (File.Exists(battleHeaderPath))
        {
            files["lua_scripts\\battle_script_header.lua"] = File.ReadAllBytes(battleHeaderPath);
        }

        // Pack the 4 dedicated Rome II clone Lua modules + Battle module (Level 1 + Level 2 probe) when present.
        string[] cloneModules =
        [
            "twai_r2_planner.lua",
            "twai_r2_extender.lua",
            "twai_r2_diplomacy.lua",
            "twai_r2_console.lua",
            "twai_r2_battle.lua"
        ];
        foreach (var modFile in cloneModules)
        {
            var full = Path.Combine(rome2TemplateDirectory, modFile);
            if (File.Exists(full))
            {
                files[$"lua_scripts\\{modFile}"] = File.ReadAllBytes(full);
            }
        }

        // Level 2 Battle VM controller (MIT pattern inspired by twaitwai/TWAI-Rome2_Battle-AI).
        var battleVmPath = Path.Combine(rome2TemplateDirectory, "twai_r2_battle_vm.lua");
        if (File.Exists(battleVmPath))
        {
            files["twaihub\\twai_r2_battle_vm.lua"] = File.ReadAllBytes(battleVmPath);
        }

        Pfh4PackFile.WriteModPack(outputPackPath, files, Pfh4PackType.Mod);
    }

    public static Rome2BackupManifest Install(
        string packSourcePath,
        string rome2DataDirectory,
        string scriptsDirectory,
        string backupDirectory,
        bool checkRunningProcess = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packSourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(rome2DataDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(scriptsDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(backupDirectory);

        if (checkRunningProcess && IsRome2Running())
        {
            throw new InvalidOperationException("Rome2.exe está en ejecución. Cierra el juego antes de instalar o restaurar el mod.");
        }

        if (!File.Exists(packSourcePath))
        {
            throw new FileNotFoundException($"No existe el paquete: {packSourcePath}", packSourcePath);
        }

        if (!Directory.Exists(rome2DataDirectory))
        {
            throw new DirectoryNotFoundException($"No existe la carpeta data de Rome II: {rome2DataDirectory}");
        }

        // Verify PFH4 pack integrity before copying anywhere.
        var (header, entries) = Pfh4PackFile.ReadIndex(packSourcePath);
        if (header.PackType != Pfh4PackType.Mod || entries.Count == 0)
        {
            throw new InvalidDataException($"El paquete {packSourcePath} no es un mod PFH4 válido.");
        }

        Directory.CreateDirectory(scriptsDirectory);
        Directory.CreateDirectory(backupDirectory);

        var userScriptPath = Path.Combine(scriptsDirectory, "user.script.txt");
        var existed = File.Exists(userScriptPath);
        string? origBase64 = null;
        string? origSha = null;
        string currentText = string.Empty;

        if (existed)
        {
            var origBytes = File.ReadAllBytes(userScriptPath);
            origBase64 = Convert.ToBase64String(origBytes);
            origSha = ProposalIntegrity.Fingerprint(origBase64).Sha256Hex;
            currentText = DecodeUserScript(origBytes);
        }

        var targetPack = Path.Combine(rome2DataDirectory, PackFileName);
        var packBytes = File.ReadAllBytes(packSourcePath);
        var packSha = ComputeBytesSha256(packBytes);
        var tmpPack = $"{targetPack}.{Guid.NewGuid():N}.tmp";
        File.WriteAllBytes(tmpPack, packBytes);
        File.Move(tmpPack, targetPack, overwrite: true);

        // Total War Rome II expects user.script.txt in UTF-16 LE with BOM.
        var updatedText = AddModDirective(currentText, ModDirective);
        var tmpScript = $"{userScriptPath}.{Guid.NewGuid():N}.tmp";
        File.WriteAllBytes(tmpScript, EncodeUtf16LeWithBom(updatedText));
        File.Move(tmpScript, userScriptPath, overwrite: true);

        var manifest = new Rome2BackupManifest(
            PackFileName,
            Path.GetFullPath(rome2DataDirectory),
            Path.GetFullPath(scriptsDirectory),
            existed,
            origBase64,
            origSha,
            packSha,
            DateTimeOffset.UtcNow);

        var backupPath = Path.Combine(backupDirectory, "backup.json");
        var tmpBackup = $"{backupPath}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(tmpBackup, JsonSerializer.Serialize(manifest, JsonOptions), Encoding.UTF8);
        File.Move(tmpBackup, backupPath, overwrite: true);

        return manifest;
    }

    public static bool Uninstall(string backupDirectory, bool checkRunningProcess = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupDirectory);
        if (checkRunningProcess && IsRome2Running())
        {
            throw new InvalidOperationException("Rome2.exe está en ejecución. Cierra el juego antes de restaurar.");
        }

        var backupPath = Path.Combine(backupDirectory, "backup.json");
        if (!File.Exists(backupPath))
        {
            return false;
        }

        var manifest = JsonSerializer.Deserialize<Rome2BackupManifest>(File.ReadAllText(backupPath, Encoding.UTF8), JsonOptions);
        if (manifest is null)
        {
            return false;
        }

        var targetPack = Path.Combine(manifest.DataDirectory, manifest.PackFileName);
        if (File.Exists(targetPack))
        {
            File.Delete(targetPack);
        }

        var userScriptPath = Path.Combine(manifest.ScriptsDirectory, "user.script.txt");
        if (manifest.UserScriptExisted && manifest.OriginalUserScriptBase64 is not null)
        {
            var origBytes = Convert.FromBase64String(manifest.OriginalUserScriptBase64);
            var tmpScript = $"{userScriptPath}.{Guid.NewGuid():N}.tmp";
            File.WriteAllBytes(tmpScript, origBytes);
            File.Move(tmpScript, userScriptPath, overwrite: true);
        }
        else if (File.Exists(userScriptPath))
        {
            File.Delete(userScriptPath);
        }

        File.Delete(backupPath);
        return true;
    }

    private static string AddModDirective(string existing, string directive)
    {
        if (existing.Contains(directive, StringComparison.OrdinalIgnoreCase))
        {
            return existing;
        }

        var normalized = existing.TrimEnd();
        return string.IsNullOrEmpty(normalized)
            ? directive + "\r\n"
            : normalized + "\r\n" + directive + "\r\n";
    }

    private static string DecodeUserScript(byte[] bytes)
    {
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        }

        return Encoding.UTF8.GetString(bytes);
    }

    private static byte[] EncodeUtf16LeWithBom(string text)
    {
        var body = Encoding.Unicode.GetBytes(text);
        var result = new byte[2 + body.Length];
        result[0] = 0xFF;
        result[1] = 0xFE;
        Buffer.BlockCopy(body, 0, result, 2, body.Length);
        return result;
    }

    private static string ComputeBytesSha256(byte[] bytes) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
}
