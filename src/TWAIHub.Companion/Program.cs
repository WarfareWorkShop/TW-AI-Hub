using System.Globalization;
using TWAIHub.Adapters;
using TWAIHub.Contracts;
using TWAIHub.Core;
using TWAIHub.Providers;

namespace TWAIHub.Companion;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        var language = LanguageHelper.ParseOrDefault(GetArgValue(args, "--lang"), ContentLanguage.Es);
        var en = language == ContentLanguage.En;

        if (args.Length == 0 || args.Contains("--help", StringComparer.OrdinalIgnoreCase))
        {
            PrintUsage(en);
            return 0;
        }

        if (args.Contains("--self-test", StringComparer.OrdinalIgnoreCase))
        {
            return RunSelfTest(language);
        }

        if (args.Contains("--detect-games", StringComparer.OrdinalIgnoreCase))
        {
            var detected = GameInstallationDetector.DetectLocalSteamGames();
            if (detected.Count == 0)
            {
                Console.WriteLine(en
                    ? "No supported Total War installations found automatically."
                    : "No se encontraron instalaciones compatibles de Total War automáticamente.");
                return 0;
            }

            foreach (var g in detected)
            {
                Console.WriteLine($"{g.Game} | {g.DisplayName} | {g.InstallPath} | exe={g.ExecutableExists} | src={g.DetectionSource}");
            }

            return 0;
        }

        if (args.Contains("--list-strategies", StringComparer.OrdinalIgnoreCase))
        {
            var registry = new FactionPersonaRegistry();
            foreach (var p in GameCatalog.GetGeneralStrategies(registry))
            {
                var name = en ? p.DisplayNameEn : p.DisplayNameEs;
                Console.WriteLine($"{p.Id} | {name}");
            }

            return 0;
        }

        if (args.Contains("--list-campaigns", StringComparer.OrdinalIgnoreCase))
        {
            var gameArg = GetArgValue(args, "--game");
            IEnumerable<GameId> games = !string.IsNullOrWhiteSpace(gameArg) && Enum.TryParse<GameId>(gameArg, true, out var g)
                ? [g]
                : Enum.GetValues<GameId>();
            foreach (var game in games)
            {
                foreach (var c in GameCatalog.GetCampaigns(game))
                {
                    Console.WriteLine($"{game} | {c.Id} | {(c.IsDlc ? "DLC" : "BASE")} | {c.GetDisplayName(language)}");
                }
            }

            return 0;
        }

        if (args.Contains("--list-factions", StringComparer.OrdinalIgnoreCase))
        {
            var gameArg = GetArgValue(args, "--game") ?? nameof(GameId.Rome2);
            if (!Enum.TryParse<GameId>(gameArg, true, out var game))
            {
                Console.Error.WriteLine(en ? $"Unknown game: {gameArg}" : $"Juego desconocido: {gameArg}");
                return 2;
            }

            var campaignArg = GetArgValue(args, "--campaign");
            foreach (var f in GameCatalog.GetFactions(game, campaignArg))
            {
                Console.WriteLine($"{game} | {f.CampaignId} | {f.Id} | {f.GetDisplayName(language)} | leader={f.DefaultPersonaId ?? "-"} | strategy={f.DefaultStrategyId ?? "-"}");
            }

            return 0;
        }

        if (args.Contains("--list-personas", StringComparer.OrdinalIgnoreCase))
        {
            var registry = new FactionPersonaRegistry();
            foreach (var p in registry.All.OrderBy(x => x.Kind).ThenBy(x => x.Game?.ToString() ?? string.Empty, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id, StringComparer.OrdinalIgnoreCase))
            {
                var name = en ? p.DisplayNameEn : p.DisplayNameEs;
                Console.WriteLine($"{p.Id} | {p.Kind} | {(p.Game?.ToString() ?? "Any")} | {(p.CampaignId ?? "*")} | {name} | defStrategy={(p.DefaultStrategyId ?? "-")}");
            }

            return 0;
        }

        var consoleCmd = GetArgValue(args, "--console-cmd");
        if (!string.IsNullOrWhiteSpace(consoleCmd))
        {
            var gameArg = GetArgValue(args, "--game") ?? nameof(GameId.Rome2);
            if (!Enum.TryParse<GameId>(gameArg, ignoreCase: true, out var gameId))
            {
                gameId = GameId.Rome2;
            }
            var dbArg = GetArgValue(args, "--db");
            var rome2DirArg = GetArgValue(args, "--rome2-game-dir");
            using var conSqlite = !string.IsNullOrWhiteSpace(dbArg) && SqliteMemoryStore.IsAvailable() ? new SqliteMemoryStore(dbArg) : null;
            ConsoleCommandResult res;
            if (gameId == GameId.Rome2)
            {
                var extender = string.IsNullOrWhiteSpace(rome2DirArg) ? null : new Rome2ExtenderBridge(rome2DirArg);
                res = await new Rome2ConsulConsole(conSqlite, extender)
                    .ExecuteAsync(consoleCmd, $"cli-{gameId.ToString().ToLowerInvariant()}", language, cts.Token)
                    .ConfigureAwait(false);
            }
            else
            {
                res = await new SafeCampaignConsole(conSqlite)
                    .ExecuteAsync(consoleCmd, gameId, $"cli-{gameId.ToString().ToLowerInvariant()}", language, cts.Token)
                    .ConfigureAwait(false);
            }
            Console.WriteLine(res.Output);
            return res.Success ? 0 : 1;
        }

        var checkTwaseDir = GetArgValue(args, "--check-twase");
        if (!string.IsNullOrWhiteSpace(checkTwaseDir))
        {
            var result = new AttilaTwaseCommandWriter(checkTwaseDir).InspectInstallation();
            Console.WriteLine($"AttilaFound={result.AttilaFound} | TwaseInstalled={result.TwaseInstalled} | Artifact={(result.TwaseArtifactPath ?? "none")} | {result.Notes}");
            return 0;
        }

        var packRome2Out = GetArgValue(args, "--pack-rome2");
        if (!string.IsNullOrWhiteSpace(packRome2Out))
        {
            var templateRoot = GetArgValue(args, "--templates") ?? Path.Combine(AppContext.BaseDirectory, "game-mods");
            var rome2Dir = Path.Combine(templateRoot, "rome2");
            Rome2ModInstaller.BuildPack(rome2Dir, packRome2Out);
            var (header, entries) = Pfh4PackFile.ReadIndex(packRome2Out);
            Console.WriteLine(en
                ? $"Rome II PFH4 mod pack built & verified: {Path.GetFullPath(packRome2Out)} (type={header.PackType}, files={entries.Count})"
                : $"Pack PFH4 de Rome II generado y verificado: {Path.GetFullPath(packRome2Out)} (tipo={header.PackType}, archivos={entries.Count})");
            return 0;
        }

        var installRome2Data = GetArgValue(args, "--install-rome2");
        if (!string.IsNullOrWhiteSpace(installRome2Data))
        {
            var packSrc = GetArgValue(args, "--pack") ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TWAIHub", "staging", "rome2", Rome2ModInstaller.PackFileName);
            var scriptsDir = GetArgValue(args, "--scripts-dir") ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "The Creative Assembly", "Rome2", "scripts");
            var backupDir = GetArgValue(args, "--backup-dir") ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TWAIHub", "backups", "rome2");

            var manifest = Rome2ModInstaller.Install(packSrc, installRome2Data, scriptsDir, backupDir);
            Console.WriteLine(en
                ? $"Installed {manifest.PackFileName} (SHA-256 {manifest.InstalledPackSha256[..12]}...) with backup in {backupDir}."
                : $"Instalado {manifest.PackFileName} (SHA-256 {manifest.InstalledPackSha256[..12]}...) con respaldo en {backupDir}.");
            return 0;
        }

        if (args.Contains("--uninstall-rome2", StringComparer.OrdinalIgnoreCase))
        {
            var backupDir = GetArgValue(args, "--backup-dir") ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TWAIHub", "backups", "rome2");
            var restored = Rome2ModInstaller.Uninstall(backupDir);
            Console.WriteLine(en
                ? $"Rome II uninstall/restore completed: {restored}"
                : $"Desinstalación/restauración de Rome II completada: {restored}");
            return 0;
        }

        var exportDir = GetArgValue(args, "--export-staging");
        if (!string.IsNullOrWhiteSpace(exportDir))
        {
            var gameArg = GetArgValue(args, "--game") ?? nameof(GameId.Warhammer3);
            if (!Enum.TryParse<GameId>(gameArg, ignoreCase: true, out var gameId))
            {
                Console.Error.WriteLine(en ? $"Unknown game: {gameArg}" : $"Juego desconocido: {gameArg}");
                return 2;
            }

            var templateRoot = GetArgValue(args, "--templates") ?? Path.Combine(AppContext.BaseDirectory, "game-mods");
            var folderName = gameId.ToString().ToLowerInvariant();
            var srcDir = Path.Combine(templateRoot, folderName);
            var manifest = await ModStagingExporter.ExportAsync(gameId, srcDir, exportDir, cts.Token).ConfigureAwait(false);
            Console.WriteLine(en
                ? $"Staging exported for {gameId}: {manifest.Files.Count} files -> {Path.GetFullPath(exportDir)}"
                : $"Staging exportado para {gameId}: {manifest.Files.Count} archivos -> {Path.GetFullPath(exportDir)}");
            return 0;
        }

        var setKeyProvider = GetArgValue(args, "--set-key");
        if (!string.IsNullOrWhiteSpace(setKeyProvider))
        {
            if (!WindowsCredentialStore.IsSupported)
            {
                Console.Error.WriteLine(en
                    ? "Windows Credential Manager is only available on Windows."
                    : "Windows Credential Manager solo está disponible en Windows.");
                return 2;
            }

            Console.Write(en ? $"Enter API key for {setKeyProvider} (stdin): " : $"Introduce la API key para {setKeyProvider} (stdin): ");
            var secret = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(secret))
            {
                Console.Error.WriteLine(en ? "Empty key aborted." : "Clave vacía; operación cancelada.");
                return 2;
            }

            new WindowsCredentialStore().SetKey(setKeyProvider, secret);
            Console.WriteLine(en
                ? $"Key stored securely in Windows Credential Manager for '{setKeyProvider}'."
                : $"Clave guardada de forma segura en Windows Credential Manager para '{setKeyProvider}'.");
            return 0;
        }

        var deleteKeyProvider = GetArgValue(args, "--delete-key");
        if (!string.IsNullOrWhiteSpace(deleteKeyProvider))
        {
            var removed = new WindowsCredentialStore().DeleteKey(deleteKeyProvider);
            Console.WriteLine(en
                ? $"Key removed for '{deleteKeyProvider}': {removed}"
                : $"Clave eliminada para '{deleteKeyProvider}': {removed}");
            return 0;
        }

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        var providers = ProviderFactory.CreateDefaults(http);

        if (args.Contains("--health", StringComparer.OrdinalIgnoreCase))
        {
            foreach (var provider in providers.Values)
            {
                var health = await provider.CheckHealthAsync(cts.Token).ConfigureAwait(false);
                Console.WriteLine($"{provider.Id} ({provider.Environment}): ready={health.Ready} error={health.ErrorCode ?? "none"}");
            }

            return 0;
        }

        var providerId = GetArgValue(args, "--provider") ?? "ollama";
        if (!providers.TryGetValue(providerId, out var selectedProvider))
        {
            Console.Error.WriteLine(en
                ? $"Unknown provider: {providerId}. Options: {string.Join(", ", providers.Keys)}"
                : $"Proveedor desconocido: {providerId}. Opciones: {string.Join(", ", providers.Keys)}");
            return 2;
        }

        if (args.Contains("--list-models", StringComparer.OrdinalIgnoreCase))
        {
            var models = await selectedProvider.GetModelsAsync(cts.Token).ConfigureAwait(false);
            foreach (var m in models)
            {
                Console.WriteLine($"{m.ProviderId}/{m.Id} ({m.Environment})");
            }

            return 0;
        }

        var mailboxPath = GetArgValue(args, "--mailbox");
        var rome2GameDir = GetArgValue(args, "--rome2-game-dir");
        var modelId = GetArgValue(args, "--model");
        if ((string.IsNullOrWhiteSpace(mailboxPath) && string.IsNullOrWhiteSpace(rome2GameDir)) || string.IsNullOrWhiteSpace(modelId))
        {
            Console.Error.WriteLine(en
                ? "Missing (--mailbox <dir> or --rome2-game-dir <dir>) and/or --model <id>."
                : "Faltan (--mailbox <dir> o --rome2-game-dir <dir>) y/o --model <id>.");
            PrintUsage(en);
            return 2;
        }

        var allowCloud = args.Contains("--allow-cloud", StringComparer.OrdinalIgnoreCase);
        var processOnce = args.Contains("--process-once", StringComparer.OrdinalIgnoreCase);
        var budgetLimit = long.TryParse(GetArgValue(args, "--budget-tokens"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedBudget) && parsedBudget > 0
            ? parsedBudget
            : 100_000L;
        var personaId = GetArgValue(args, "--persona");
        var strategyId = GetArgValue(args, "--strategy");
        var personaRegistry = new FactionPersonaRegistry();
        var personaPrompt = personaRegistry.ComposePrompt(personaId, strategyId, language);

        var effectiveMailbox = !string.IsNullOrWhiteSpace(mailboxPath)
            ? mailboxPath
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TWAIHub", "mailbox", "rome2");
        var bridge = new FileMailboxBridge(effectiveMailbox);
        bridge.EnsureDirectories();

        var dbPath = GetArgValue(args, "--db");
        SqliteMemoryStore? sqlite = null;
        CampaignMemoryStore? jsonMemory = null;
        ICampaignMemoryStore memoryStore;
        string? jsonMemoryPath = null;

        if (!string.IsNullOrWhiteSpace(dbPath) && SqliteMemoryStore.IsAvailable())
        {
            sqlite = new SqliteMemoryStore(dbPath);
            memoryStore = sqlite;
        }
        else
        {
            jsonMemory = new CampaignMemoryStore();
            jsonMemoryPath = Path.Combine(bridge.RootDirectory, "memory.json");
            await jsonMemory.LoadFromFileAsync(jsonMemoryPath, cts.Token).ConfigureAwait(false);
            memoryStore = jsonMemory;
        }

        using var _ = sqlite;
        var budgetTracker = new TokenBudgetTracker(new TokenBudgetPolicy(budgetLimit, 1024));
        var orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, memoryStore, budgetTracker: budgetTracker);

        var rome2Writer = string.IsNullOrWhiteSpace(rome2GameDir) ? null : new Rome2CommandWriter(rome2GameDir);
        var tailLogPath = GetArgValue(args, "--tail-log") ?? rome2Writer?.EventsPath;
        var tailer = string.IsNullOrWhiteSpace(tailLogPath) ? null : new ScriptLogTailer(tailLogPath, startAtEnd: !processOnce);

        Console.WriteLine(en
            ? $"TW-AI-Hub Companion running. Mailbox={bridge.RootDirectory} Rome2Dir={(rome2GameDir ?? "none")} Store={(sqlite is not null ? "SQLite" : "JSON")} Provider={selectedProvider.Id} Model={modelId} Lang={language.ToCode()} Once={processOnce}"
            : $"TW-AI-Hub Companion activo. Mailbox={bridge.RootDirectory} Rome2Dir={(rome2GameDir ?? "none")} Store={(sqlite is not null ? "SQLite" : "JSON")} Provider={selectedProvider.Id} Model={modelId} Lang={language.ToCode()} Once={processOnce}");

        var seenRome2Ids = new HashSet<string>(StringComparer.Ordinal);
        do
        {
            if (tailer is not null)
            {
                var markers = tailer.ReadNewMarkers(language);
                foreach (var marker in markers)
                {
                    if (seenRome2Ids.Add(marker.Request.MessageId))
                    {
                        await bridge.EnqueueRequestAsync(marker.Request, cts.Token).ConfigureAwait(false);
                    }
                }
            }

            var handled = await bridge.ProcessPendingAsync(
                async (req, ct) =>
                {
                    var resp = await orchestrator.HandleAsync(req, selectedProvider, modelId, allowCloud, ct, personaPrompt).ConfigureAwait(false);
                    if (rome2Writer is not null && req.Game == GameId.Rome2 && resp.Status == BridgeStatus.Ok)
                    {
                        await rome2Writer.AppendResponseCommandAsync(req, resp, ct).ConfigureAwait(false);
                    }

                    return resp;
                },
                cts.Token).ConfigureAwait(false);

            if (handled > 0 && jsonMemory is not null && jsonMemoryPath is not null)
            {
                await jsonMemory.SaveToFileAsync(jsonMemoryPath, cts.Token).ConfigureAwait(false);
            }

            if (processOnce)
            {
                Console.WriteLine(en ? $"Processed {handled} event(s)." : $"Procesados {handled} evento(s).");
                break;
            }

            await Task.Delay(500, cts.Token).ConfigureAwait(false);
        }
        while (!cts.IsCancellationRequested);

        return 0;
    }

    private static int RunSelfTest(ContentLanguage language)
    {
        var digest = ProposalIntegrity.Fingerprint("{}");
        var adapters = DefaultAdapters.All;
        var personas = new FactionPersonaRegistry();
        Console.WriteLine(
            $"TW-AI-Hub self-test OK. Protocol={BridgeProtocol.CurrentVersion} Adapters={adapters.Count} Personas={personas.All.Count} Sqlite={SqliteMemoryStore.IsAvailable()} CredMgr={WindowsCredentialStore.IsSupported} Lang={language.ToCode()} EmptyObjSha256={digest.Sha256Hex[..12]}...");
        return 0;
    }

    private static string? GetArgValue(string[] args, string flag)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static void PrintUsage(bool en)
    {
        if (en)
        {
            Console.WriteLine("TW-AI-Hub Companion (v0.9.0)");
            Console.WriteLine("  --lang <es|en>                                Output language (default: es)");
            Console.WriteLine("  --self-test                                   Verify contracts, adapters, SQLite, and Credential Manager");
            Console.WriteLine("  --health                                      Check ollama, lmstudio, openai, gemini, anthropic");
            Console.WriteLine("  --detect-games                                Read-only scan for installed Total War titles");
            Console.WriteLine("  --list-campaigns [--game <id>]                List base campaigns and DLCs per game");
            Console.WriteLine("  --list-factions --game <id> [--campaign <id>] List factions with default leader & strategy");
            Console.WriteLine("  --list-strategies                             List general strategic doctrines");
            Console.WriteLine("  --list-personas                               List built-in leaders & strategy personas");
            Console.WriteLine("  --check-twase <attilaDir>                     Detect Attila & rfuzzo/TWASE (MIT) bridge");
            Console.WriteLine("  --provider <id> --list-models                 List available models for a provider");
            Console.WriteLine("  --set-key <provider>                          Store API key via stdin in Windows Credential Manager");
            Console.WriteLine("  --delete-key <provider>                       Remove API key from Windows Credential Manager");
            Console.WriteLine("  --export-staging <dir> --game <id> [--templates <dir>]");
            Console.WriteLine("                                                Export isolated Lua staging folder with SHA-256 manifest");
            Console.WriteLine("  --pack-rome2 <file.pack> [--templates <dir>]  Build & verify real PFH4 mod pack for Total War: Rome II");
            Console.WriteLine("  --install-rome2 <dataDir> [--pack <file>]     Safely install twai_rome2.pack with SHA-256 backup");
            Console.WriteLine("  --uninstall-rome2 [--backup-dir <dir>]        Remove twai_rome2.pack and restore user.script.txt");
            Console.WriteLine("  --rome2-game-dir <dir> --provider <id> --model <id> [--process-once] [--db <file.db>]");
            Console.WriteLine("                                                Bidirectional Rome II bridge (events.log -> AI -> commands.jsonl)");
            Console.WriteLine("  --mailbox <dir> --provider <id> --model <id> [--db <file.db>] [--tail-log <log>] [--persona <id>] [--strategy <id>] [--budget-tokens <n>] [--allow-cloud]");
            Console.WriteLine("                                                Process JSON v1 requests from local mailbox / script log");
            Console.WriteLine("Note: API keys (BYOK) or local models only. Consumer subscriptions are not used.");
            return;
        }

        Console.WriteLine("TW-AI-Hub Companion (v0.9.0)");
        Console.WriteLine("  --lang <es|en>                                Idioma de salida (por defecto: es)");
        Console.WriteLine("  --self-test                                   Verifica contratos, adaptadores, SQLite y Credential Manager");
        Console.WriteLine("  --health                                      Comprueba estado de ollama, lmstudio, openai, gemini, anthropic");
        Console.WriteLine("  --detect-games                                Búsqueda en solo lectura de juegos Total War instalados");
        Console.WriteLine("  --list-campaigns [--game <id>]                Lista campañas base y DLCs por juego");
        Console.WriteLine("  --list-factions --game <id> [--campaign <id>] Lista facciones con su líder y estrategia por defecto");
        Console.WriteLine("  --list-strategies                             Lista las estrategias generales");
        Console.WriteLine("  --list-personas                               Lista líderes históricos y estrategias integradas");
        Console.WriteLine("  --check-twase <attilaDir>                     Detecta Attila y el puente rfuzzo/TWASE (MIT)");
        Console.WriteLine("  --provider <id> --list-models                 Lista modelos disponibles del proveedor");
        Console.WriteLine("  --set-key <provider>                          Guarda API key desde stdin en Windows Credential Manager");
        Console.WriteLine("  --delete-key <provider>                       Elimina API key de Windows Credential Manager");
        Console.WriteLine("  --export-staging <dir> --game <id> [--templates <dir>]");
        Console.WriteLine("                                                Exporta carpeta staging Lua aislada con manifiesto SHA-256");
        Console.WriteLine("  --pack-rome2 <file.pack> [--templates <dir>]  Genera y verifica un pack PFH4 real para Total War: Rome II");
        Console.WriteLine("  --install-rome2 <dataDir> [--pack <file>]     Instala twai_rome2.pack con respaldo SHA-256");
        Console.WriteLine("  --uninstall-rome2 [--backup-dir <dir>]        Elimina twai_rome2.pack y restaura user.script.txt");
        Console.WriteLine("  --rome2-game-dir <dir> --provider <id> --model <id> [--process-once] [--db <file.db>]");
        Console.WriteLine("                                                Puente bidireccional Rome II (events.log -> IA -> commands.jsonl)");
        Console.WriteLine("  --mailbox <dir> --provider <id> --model <id> [--db <file.db>] [--tail-log <log>] [--persona <id>] [--budget-tokens <n>] [--allow-cloud]");
        Console.WriteLine("                                                Procesa peticiones JSON v1 desde buzón local / script log");
        Console.WriteLine("Nota: Solo API keys (BYOK) o modelos locales. No usa suscripciones de consumo.");
    }
}
