using System.IO;
using System.Net.Http;
using TWAIHub.Adapters;
using TWAIHub.Contracts;
using TWAIHub.Core;
using TWAIHub.Providers;

namespace TWAIHub.Studio;

public sealed class StudioController : IDisposable
{
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private readonly IMutableApiKeyStore _credentialStore;
    private readonly IApiKeyStore _compositeKeys;
    private readonly SqliteMemoryStore? _sqlite;
    private readonly ICampaignMemoryStore _memory;
    private readonly TokenBudgetTracker _budget;
    private readonly DiplomacyOrchestrator _orchestrator;
    private readonly BattleAdvisorService _battleAdvisor;
    private readonly VoiceSynthesisService _voice;
    private readonly string? _settingsPath;
    private IReadOnlyDictionary<string, IAIProvider> _providers;

    public StudioController(
        HttpClient? httpClient = null,
        IMutableApiKeyStore? credentialStore = null,
        string? databasePath = null,
        string? settingsPath = null)
    {
        _ownsHttp = httpClient is null;
        // Local 35B+ and remote LM Link models routinely need 20-90s to respond.
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(180) };
        _credentialStore = credentialStore ?? new WindowsCredentialStore();
        _compositeKeys = new CompositeApiKeyStore(_credentialStore, new EnvironmentApiKeyStore());
        _settingsPath = settingsPath;

        Settings = settingsPath is null ? StudioSettings.Default : StudioSettingsStore.Load(settingsPath);
        _providers = ProviderFactory.CreateDefaults(_http, _compositeKeys, Settings.OllamaBaseUrl, Settings.LmStudioBaseUrl);

        if (!string.IsNullOrWhiteSpace(databasePath) && SqliteMemoryStore.IsAvailable())
        {
            _sqlite = new SqliteMemoryStore(databasePath);
            _memory = _sqlite;
        }
        else
        {
            _memory = new CampaignMemoryStore();
        }

        _budget = new TokenBudgetTracker(new TokenBudgetPolicy(100_000, 1024));
        _orchestrator = new DiplomacyOrchestrator(DefaultAdapters.All, _memory, budgetTracker: _budget);
        Personas = new FactionPersonaRegistry();
        FactionRouter = new DynamicFactionRouter();
        _battleAdvisor = new BattleAdvisorService(_sqlite, Personas);
        _voice = new VoiceSynthesisService(_http);
        LocalVoicesDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TWAIHub",
            "voices");
        Directory.CreateDirectory(LocalVoicesDirectory);
    }

    public StudioSettings Settings { get; private set; }
    public FactionPersonaRegistry Personas { get; }
    public DynamicFactionRouter FactionRouter { get; }
    public string LocalVoicesDirectory { get; }
    public static IReadOnlyList<IGameAdapter> Adapters => DefaultAdapters.All;
    public IReadOnlyCollection<string> ProviderIds => _providers.Keys.ToArray();
    public bool UsingSqlite => _sqlite is not null;

    public void UpdateLocalServerUrls(string ollamaUrl, string lmStudioUrl)
    {
        var validOllama = ProviderFactory.NormalizeAndValidateUrl(ollamaUrl);
        var validLmStudio = ProviderFactory.NormalizeAndValidateUrl(lmStudioUrl);
        _providers = ProviderFactory.CreateDefaults(_http, _compositeKeys, validOllama, validLmStudio);
        Settings = Settings with { OllamaBaseUrl = validOllama, LmStudioBaseUrl = validLmStudio };
        PersistSettings();
    }

    public void UpdateSelection(
        GameId game,
        string providerId,
        string? modelId,
        ContentLanguage language,
        string? campaignId = null,
        string? factionId = null,
        string? personaId = null,
        string? strategyId = null,
        SessionPlayMode? playMode = null,
        AiAlignmentRole? aiRole = null,
        VoiceProviderKind? voiceProvider = null,
        string? voiceSelection = null)
    {
        Settings = Settings with
        {
            SelectedGame = game,
            SelectedProviderId = providerId,
            SelectedModelId = modelId,
            Language = language,
            SelectedCampaignId = campaignId ?? Settings.SelectedCampaignId,
            SelectedFactionId = factionId ?? Settings.SelectedFactionId,
            SelectedPersonaId = personaId ?? Settings.SelectedPersonaId,
            SelectedStrategyId = strategyId ?? Settings.SelectedStrategyId,
            PlayMode = playMode ?? Settings.PlayMode,
            AiRole = aiRole ?? Settings.AiRole,
            VoiceProvider = voiceProvider ?? Settings.VoiceProvider,
            VoiceSelection = voiceSelection ?? Settings.VoiceSelection
        };
        FactionRouter.SetActiveFallback(new FactionAiAssignment(
            Settings.SelectedGame,
            Settings.SelectedFactionId ?? "player",
            Settings.AiRole,
            Settings.SelectedPersonaId,
            Settings.SelectedStrategyId,
            Settings.SelectedProviderId,
            Settings.SelectedModelId));
        PersistSettings();
    }

    public void UpdateModFeatures(ModFeaturesConfig features)
    {
        ArgumentNullException.ThrowIfNull(features);
        Settings = Settings with
        {
            EnableSpatialPlanner = features.EnableSpatialPlanner,
            EnableExtenderBridge = features.EnableExtenderBridge,
            EnableLivingDiplomacy = features.EnableLivingDiplomacy,
            EnableSafeConsole = features.EnableSafeConsole,
            EnableBattleMode = features.EnableBattleMode,
            EnableBattleLevel2 = features.EnableBattleLevel2
        };
        PersistSettings();
        SyncRome2FeatureConfigIfInstalled();
    }

    public bool SyncRome2FeatureConfigIfInstalled()
    {
        var detected = DetectGames().FirstOrDefault(g => g.Game == GameId.Rome2);
        if (detected is null)
        {
            return false;
        }

        try
        {
            Rome2FeatureConfigWriter.Write(detected.InstallPath, Settings.ToModFeaturesConfig());
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    public VoiceSettings CurrentVoiceSettings() =>
        new(Settings.VoiceProvider, Settings.VoiceSelection, LocalVoicesDirectory, Settings.VoiceProvider != VoiceProviderKind.None);

    public IReadOnlyList<string> GetAvailableVoices(VoiceProviderKind kind, IEnumerable<string>? loadedModels = null) =>
        kind switch
        {
            VoiceProviderKind.WindowsNative => VoiceSynthesisService.ListWindowsVoices(),
            VoiceProviderKind.LocalAiModel => loadedModels?.ToList() ?? [],
            VoiceProviderKind.LocalVoicePack => VoiceSynthesisService.DiscoverLocalVoicePacks(LocalVoicesDirectory),
            _ => []
        };

    public Task<VoicePlaybackResult> SpeakIfAllowedAsync(string text, AiAlignmentRole role, CancellationToken cancellationToken) =>
        _voice.SpeakIfAllowedAsync(text, role, CurrentVoiceSettings(), Settings.LmStudioBaseUrl, cancellationToken);

    public async Task<BattleDirectiveResult> HandleBattleEventAsync(
        BattleEventEnvelope battleEvent,
        AiAlignmentRole role,
        string providerId,
        string modelId,
        bool allowCloudTransmission,
        string? leaderId,
        string? strategyId,
        ContentLanguage language,
        CancellationToken cancellationToken)
    {
        if (!_providers.TryGetValue(providerId, out var provider))
        {
            throw new ArgumentException($"Unknown provider: {providerId}", nameof(providerId));
        }

        var enrichedEvent = battleEvent;
        if (battleEvent.Game == GameId.Rome2)
        {
            var telemetry = ReadRome2LiveBattleState()?.FormatSummary(language);
            if (!string.IsNullOrWhiteSpace(telemetry))
            {
                enrichedEvent = battleEvent with
                {
                    Summary = $"{battleEvent.Summary} | {telemetry}"
                };
            }
        }

        var result = await _battleAdvisor.HandleBattleEventAsync(
            enrichedEvent, role, provider, modelId, allowCloudTransmission,
            leaderId, strategyId, CurrentVoiceSettings(), language, cancellationToken).ConfigureAwait(false);

        if (result.ShouldSpeakAloud)
        {
            _ = await SpeakIfAllowedAsync(result.NarrativeText, role, cancellationToken).ConfigureAwait(false);
        }

        return result;
    }

    public async Task<BattleDirectiveResult> SendBattleOrderAsync(
        GameId game,
        string factionId,
        string orderText,
        AiAlignmentRole role,
        string providerId,
        string modelId,
        bool allowCloudTransmission,
        string? leaderId,
        string? strategyId,
        ContentLanguage language,
        CancellationToken cancellationToken)
    {
        if (!_providers.TryGetValue(providerId, out var provider))
        {
            throw new ArgumentException($"Unknown provider: {providerId}", nameof(providerId));
        }

        var enrichedOrder = orderText;
        if (game == GameId.Rome2)
        {
            var telemetry = ReadRome2LiveBattleState()?.FormatSummary(language);
            if (!string.IsNullOrWhiteSpace(telemetry))
            {
                enrichedOrder = $"{orderText} | {telemetry}";
            }
        }

        var result = await _battleAdvisor.IssueStaffOrderAsync(
            game, factionId, "opponent", enrichedOrder, role, provider, modelId,
            allowCloudTransmission, leaderId, strategyId, CurrentVoiceSettings(), language, cancellationToken).ConfigureAwait(false);

        if (result.ShouldSpeakAloud)
        {
            _ = await SpeakIfAllowedAsync(result.NarrativeText, role, cancellationToken).ConfigureAwait(false);
        }

        return result;
    }

    public IReadOnlyList<(DateTimeOffset TimestampUtc, string EventType, AiAlignmentRole Role, string FactionId, string Directive, bool SpokeAloud, string Narrative)> GetBattleDebugLog(GameId game) =>
        _sqlite?.GetBattleDebugLog(game, 40) ?? [];

    public static BattleProbeReport? ReadRome2BattleProbe()
    {
        var detected = DetectGames().FirstOrDefault(g => g.Game == GameId.Rome2);
        return detected is null ? null : new BattleLogTailer(detected.InstallPath).ReadProbeReport();
    }

    public static Rome2BattleLiveState? ReadRome2LiveBattleState()
    {
        var detected = DetectGames().FirstOrDefault(g => g.Game == GameId.Rome2);
        return detected is null ? null : new BattleLogTailer(detected.InstallPath).ReadLiveBattleState();
    }

    public async Task<IReadOnlyList<Model>> LoadModelsAsync(string providerId, CancellationToken cancellationToken)
    {
        if (!_providers.TryGetValue(providerId, out var provider))
        {
            throw new ArgumentException($"Unknown provider: {providerId}", nameof(providerId));
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(TimeSpan.FromSeconds(10));
        return await provider.GetModelsAsync(linked.Token).ConfigureAwait(false);
    }

    public static IReadOnlyList<GameCampaignOption> GetCampaignsForGame(GameId game) =>
        GameCatalog.GetCampaigns(game);

    public IReadOnlyList<FactionPersona> GetGeneralStrategies() =>
        GameCatalog.GetGeneralStrategies(Personas);

    public IReadOnlyList<FactionPersona> GetStrategyOptionsForLeader(string? leaderId) =>
        Personas.GetStrategyOptionsForLeader(leaderId);

    public IReadOnlyList<FactionPersona> GetLeadersForCampaign(GameId game, string? campaignId) =>
        GameCatalog.GetLeadersForCampaign(Personas, game, campaignId);

    public IReadOnlyList<FactionPersona> GetPersonasForGame(GameId game) =>
        GameCatalog.GetPersonasForGame(Personas, game);

    public static IReadOnlyList<GameFactionOption> GetFactionsForGame(GameId game, string? campaignId = null) =>
        GameCatalog.GetFactions(game, campaignId);

    public string? ComposePersonaPrompt(string? personaId, string? strategyId, ContentLanguage language) =>
        Personas.BuildSoulMarkdown(personaId, strategyId, language);

    public static LaunchResult LaunchGame(GameId game, ContentLanguage language, bool preferSteamUri = true) =>
        GameLauncher.Launch(game, language, preferSteamUri);

    public static string GetCapabilitiesSummary(GameId game, ContentLanguage language) =>
        GameCatalog.GetCapabilitiesSummary(game, language);

    public async Task<IReadOnlyList<string>> CheckAllProvidersHealthAsync(CancellationToken cancellationToken)
    {
        var lines = new List<string>();
        foreach (var provider in _providers.Values)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linked.CancelAfter(TimeSpan.FromSeconds(8));
            var health = await provider.CheckHealthAsync(linked.Token).ConfigureAwait(false);
            var endpoint = provider.Id switch
            {
                "ollama" => $" @ {Settings.OllamaBaseUrl}",
                "lmstudio" => $" @ {Settings.LmStudioBaseUrl}",
                _ => string.Empty
            };
            lines.Add($"{provider.Id} ({provider.Environment}){endpoint}: ready={health.Ready} error={health.ErrorCode ?? "none"}");
        }

        return lines;
    }

    public void SaveApiKey(string providerId, string apiKey) =>
        _credentialStore.SetKey(providerId, apiKey);

    public bool DeleteApiKey(string providerId) =>
        _credentialStore.DeleteKey(providerId);

    public async Task<BridgeResponse> SendDiplomacyAsync(
        GameId game,
        string providerId,
        string modelId,
        string targetFaction,
        string message,
        string? personaId,
        bool allowCloudTransmission,
        ContentLanguage language,
        CancellationToken cancellationToken,
        string? strategyId = null,
        string? campaignId = null,
        int? turnOverride = null,
        string? contextSummaryOverride = null,
        string? playerFactionOverride = null)
    {
        if (!_providers.TryGetValue(providerId, out var provider))
        {
            throw new ArgumentException($"Unknown provider: {providerId}", nameof(providerId));
        }

        var adapter = DefaultAdapters.All.First(a => a.Game == game);
        var personaPrompt = Personas.ComposePrompt(personaId, strategyId, language);
        var resolvedCampaign = string.IsNullOrWhiteSpace(campaignId)
            ? $"studio-{game.ToString().ToLowerInvariant()}"
            : $"studio-{game.ToString().ToLowerInvariant()}-{campaignId}";

        var resolvedTurn = turnOverride ?? 1;
        var resolvedPlayerFaction = string.IsNullOrWhiteSpace(playerFactionOverride) ? "player" : playerFactionOverride;
        var resolvedContext = contextSummaryOverride;
        string? resolvedSpatial = null;

        // Auto-enrich Rome II campaign/chat prompts with live engine state from twai_rome2_state.json when available.
        if (game == GameId.Rome2 && Settings.EnableSpatialPlanner)
        {
            var detected = DetectGames().FirstOrDefault(g => g.Game == GameId.Rome2);
            if (detected is not null)
            {
                var snap = Rome2SpatialAndPlanner.ReadStateSnapshot(detected.InstallPath);
                if (snap is not null)
                {
                    if (turnOverride is null && snap.Turn > 0)
                    {
                        resolvedTurn = snap.Turn;
                    }

                    if (string.IsNullOrWhiteSpace(playerFactionOverride) && !string.IsNullOrWhiteSpace(snap.Faction))
                    {
                        resolvedPlayerFaction = snap.Faction;
                    }

                    if (!string.IsNullOrWhiteSpace(snap.CampaignId))
                    {
                        resolvedCampaign = snap.CampaignId;
                    }

                    var warsLabel = snap.Wars.Count > 0
                        ? string.Join(", ", snap.Wars)
                        : (language == ContentLanguage.En ? "none" : "ninguna");
                    var stateLine = language == ContentLanguage.En
                        ? $"[Live Rome II State] Turn={snap.Turn} Faction={snap.Faction} Treasury={snap.Treasury} Regions={snap.RegionCount} Armies={snap.ArmyCount} Wars={warsLabel}"
                        : $"[Estado real de Rome II] Turno={snap.Turn} Facción={snap.Faction} Tesoro={snap.Treasury} Regiones={snap.RegionCount} Ejércitos={snap.ArmyCount} Guerras={warsLabel}";
                    resolvedContext = string.IsNullOrWhiteSpace(resolvedContext)
                        ? stateLine
                        : $"{resolvedContext} | {stateLine}";

                    var spatialSnap = Rome2SpatialAndPlanner.BuildSpatialSnapshot(snap);
                    resolvedSpatial = SpatialAsciiMapBuilder.Render(spatialSnap, language);
                }
            }
        }

        var request = new BridgeRequest(
            BridgeProtocol.CurrentVersion,
            $"studio-{Guid.NewGuid():N}",
            game,
            resolvedCampaign,
            resolvedTurn,
            IsMultiplayer: false,
            BridgeRequestKind.Diplomacy,
            resolvedPlayerFaction,
            targetFaction,
            message,
            ContextSummary: resolvedContext,
            SpatialSummary: resolvedSpatial,
            AllowedActions: adapter.Capabilities.SupportedActions.ToList(),
            MaxOutputTokens: 900,
            Language: language);

        return await _orchestrator.HandleAsync(
            request, provider, modelId, allowCloudTransmission, cancellationToken,
            personaPrompt, Settings.ToModFeaturesConfig()).ConfigureAwait(false);
    }

    public static IReadOnlyList<DetectedGame> DetectGames() =>
        GameInstallationDetector.DetectLocalSteamGames();

    public IReadOnlyList<AuditEntry> GetRecentAudit(int limit = 25) =>
        _sqlite?.GetRecentAudit(limit) ?? [];

    public TokenUsageSummary GetTokenUsage(GameId game) =>
        _sqlite?.GetCampaignTokenUsage(game, $"studio-{game.ToString().ToLowerInvariant()}")
        ?? _budget.GetSummary(game, $"studio-{game.ToString().ToLowerInvariant()}");

    public IReadOnlyList<FactionInboxMessage> GetInbox(GameId game) =>
        _sqlite?.GetInboxMessages(game, null, 40) ?? [];

    public void MarkAllInboxRead(GameId game)
    {
        if (_sqlite is null)
        {
            return;
        }

        foreach (var msg in _sqlite.GetInboxMessages(game, null, 100).Where(m => m.Status == InboxStatus.Unread))
        {
            _sqlite.UpdateInboxStatus(msg.Id, InboxStatus.Read);
        }
    }

    public IReadOnlyList<DiplomaticPromise> GetPromises(GameId game) =>
        _sqlite?.GetPromises(game, ActiveCampaignKey(game)) ?? [];

    public IReadOnlyList<StrategicPlan> GetStrategicPlans(GameId game) =>
        _sqlite?.GetStrategicPlans(game) ?? [];

    public static TwaseDetectionResult CheckAttilaTwase()
    {
        var detected = DetectGames().FirstOrDefault(g => g.Game == GameId.Attila);
        return TwaseBridgeContract.Detect(detected?.InstallPath);
    }

    public string ActiveCampaignKey(GameId game) =>
        string.IsNullOrWhiteSpace(Settings.SelectedCampaignId)
            ? $"studio-{game.ToString().ToLowerInvariant()}"
            : $"studio-{game.ToString().ToLowerInvariant()}-{Settings.SelectedCampaignId}";

    public async Task<ConsoleCommandResult> RunConsoleCommandAsync(
        string command,
        GameId game,
        ContentLanguage language,
        CancellationToken cancellationToken)
    {
        if (!Settings.EnableSafeConsole)
        {
            return new ConsoleCommandResult(
                false,
                command,
                language == ContentLanguage.En
                    ? "Safe Sandbox Console module is disabled in Mod Features."
                    : "El módulo de Consola Sandbox está desactivado en las opciones del mod.");
        }

        if (game == GameId.Rome2)
        {
            var detected = DetectGames().FirstOrDefault(g => g.Game == GameId.Rome2);
            var extender = detected is null ? null : new Rome2ExtenderBridge(detected.InstallPath);
            var r2Console = new Rome2ConsulConsole(_sqlite, extender);
            return await r2Console.ExecuteAsync(command, ActiveCampaignKey(game), language, cancellationToken).ConfigureAwait(false);
        }

        var console = new SafeCampaignConsole(_sqlite);
        return await console.ExecuteAsync(
            command, game, ActiveCampaignKey(game), language, cancellationToken).ConfigureAwait(false);
    }

    public string GetDiagnosticsSummary(ContentLanguage language)
    {
        var digest = ProposalIntegrity.Fingerprint("{}");
        return language == ContentLanguage.En
            ? $"Protocol={BridgeProtocol.CurrentVersion} | Adapters={Adapters.Count} | Personas={Personas.All.Count} | SQLite={UsingSqlite} (Available={SqliteMemoryStore.IsAvailable()}) | CredMgr={WindowsCredentialStore.IsSupported} | Ollama={Settings.OllamaBaseUrl} | LMStudio={Settings.LmStudioBaseUrl} | EmptySha256={digest.Sha256Hex[..12]}..."
            : $"Protocolo={BridgeProtocol.CurrentVersion} | Adaptadores={Adapters.Count} | Personas={Personas.All.Count} | SQLite={UsingSqlite} (Disponible={SqliteMemoryStore.IsAvailable()}) | CredMgr={WindowsCredentialStore.IsSupported} | Ollama={Settings.OllamaBaseUrl} | LMStudio={Settings.LmStudioBaseUrl} | EmptySha256={digest.Sha256Hex[..12]}...";
    }

    private void PersistSettings()
    {
        if (!string.IsNullOrWhiteSpace(_settingsPath))
        {
            StudioSettingsStore.Save(_settingsPath, Settings);
        }
    }

    public void Dispose()
    {
        _sqlite?.Dispose();
        if (_ownsHttp)
        {
            _http.Dispose();
        }
    }
}
