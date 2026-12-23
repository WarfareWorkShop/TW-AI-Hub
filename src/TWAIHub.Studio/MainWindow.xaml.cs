using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using TWAIHub.Adapters;
using TWAIHub.Contracts;

namespace TWAIHub.Studio;

public sealed record NamedOption(string Id, string DisplayName);

public partial class MainWindow : Window, IDisposable
{
    private readonly StudioController _controller;
    private ContentLanguage _language = ContentLanguage.Es;
    private CancellationTokenSource? _modelsCts;
    private CancellationTokenSource? _bridgeCts;
    private BattleMonitorWindow? _monitorWindow;
    private bool _initializing = true;
    private bool _updatingSelectors;
    private bool _disposed;

    public MainWindow()
    {
        InitializeComponent();

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TWAIHub");
        Directory.CreateDirectory(appData);

        _controller = new StudioController(
            databasePath: Path.Combine(appData, "twaihub.db"),
            settingsPath: Path.Combine(appData, "studio-settings.json"));

        _language = _controller.Settings.Language;

        GameCombo.ItemsSource = Enum.GetValues<GameId>();
        GameCombo.SelectedItem = _controller.Settings.SelectedGame;

        ProviderCombo.ItemsSource = _controller.ProviderIds;
        ProviderCombo.SelectedItem = _controller.ProviderIds.Contains(_controller.Settings.SelectedProviderId, StringComparer.OrdinalIgnoreCase)
            ? _controller.Settings.SelectedProviderId
            : _controller.ProviderIds.First();

        KeyProviderCombo.ItemsSource = new[] { "openai", "gemini", "anthropic" };
        KeyProviderCombo.SelectedIndex = 0;

        OllamaUrlBox.Text = _controller.Settings.OllamaBaseUrl;
        LmStudioUrlBox.Text = _controller.Settings.LmStudioBaseUrl;

        ApplyLanguage();
        PopulateModeRoleVoiceSelectors(restoreSaved: true);
        LoadModFeatureCheckboxes();
        RefreshGameScopedSelectors(restoreSaved: true);
        _initializing = false;

        Loaded += async (_, _) => await RefreshModelsAsync();
        Closed += (_, _) => Dispose();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _monitorWindow?.Close();
        _modelsCts?.Cancel();
        _modelsCts?.Dispose();
        _bridgeCts?.Cancel();
        _bridgeCts?.Dispose();
        _controller.Dispose();
        GC.SuppressFinalize(this);
    }

    private void ApplyLanguage()
    {
        var s = StudioLocalization.For(_language);
        var en = _language == ContentLanguage.En;
        Title = s.WindowTitle;
        BrandSubtitle.Text = en ? "AI Campaign Companion" : "Compañero IA de Campaña";
        SpBadgeTitle.Text = en ? "Single-Player Safe" : "Solo un jugador";
        SpBadgeSub.Text = en ? "Multiplayer auto-blocked." : "Multijugador bloqueado.";
        LangButton.Content = s.ToggleLanguage;

        NavChat.Content = s.TabChat;
        NavBattle.Content = en ? "Battles (L1–L3)" : "Batallas (N1–N3)";
        NavInbox.Content = en ? "Inbox & Promises" : "Buzón y Promesas";
        NavConsole.Content = en ? "Sandbox Console" : "Consola Sandbox";
        NavProviders.Content = s.TabProviders;
        NavGames.Content = s.TabGames;
        NavMemory.Content = s.TabMemory;
        NavDiagnostics.Content = s.TabDiagnostics;
        RefreshInboxButton.Content = en ? "Refresh inbox, promises & plans" : "Actualizar buzón, promesas y planes";
        MarkInboxReadButton.Content = en ? "Mark all read" : "Marcar todo leído";
        ConsoleNotice.Text = en
            ? "Clean-room safe console (no raw Lua eval). Commands: status, map, events, acks, inbox, read, promises, promise, break, plan, plan review, soul, history, war, trade, gift."
            : "Consola segura propia (sin eval Lua arbitrario). Comandos: status, map, events, acks, inbox, read, promises, promise, break, plan, plan review, soul, history, war, trade, gift.";
        RunConsoleButton.Content = en ? "Run" : "Ejecutar";

        GameLabel.Text = s.GameLabel;
        CampaignLabel.Text = s.CampaignLabel;
        PlayModeLabel.Text = en ? "Mode:" : "Modo:";
        ProviderLabel.Text = s.ProviderLabel;
        ModelLabel.Text = s.ModelLabel;
        AiRoleLabel.Text = en ? "AI Role:" : "Rol IA:";
        PersonaLabel.Text = s.PersonaLabel;
        StrategyLabel.Text = s.StrategyLabel;
        FactionLabel.Text = s.FactionLabel;
        PinFactionAssignmentButton.Content = en ? "Assign live faction" : "Asignar facción en vivo";
        VoiceProviderLabel.Text = en ? "Voice source (Level 1):" : "Motor de voz (Nivel 1):";
        VoiceSelectionLabel.Text = en ? "Voice / local model:" : "Voz / modelo local:";
        TestVoiceButton.Content = en ? "Test voice" : "Probar voz";
        OpenMonitorButton.Content = en ? "2nd Monitor" : "2.º Monitor";
        CheckBattleProbeButton.Content = en ? "Read Level 2 Probe" : "Leer Sonda Nivel 2";
        RefreshBattleDebugButton.Content = en ? "Refresh Battle Debug" : "Actualizar Debug Batalla";
        ShowMultiFactionButton.Content = en ? "Active Multi-Faction Map" : "Ver Mapa Multifacción";
        BattleStealthNotice.Text = en
            ? "Level 3 Stealth Rule: Ally AI may speak aloud; Enemy AI stays silent (never reveals its plan) while recording every directive to Battle Debug."
            : "Regla Sigilo Nivel 3: La IA Aliada puede hablar; la IA Enemiga permanece en silencio (no delata su plan), pero registra toda directiva en Debug Batalla.";
        SendBattleOrderButton.Content = en ? "Send Staff Order" : "Enviar Orden Táctica";
        _monitorWindow?.ApplyLanguage(_language);
        LaunchGameButton.Content = en ? "▶  Launch game" : "▶  Iniciar juego";
        AutoBridgeCheck.Content = en ? "Start bridge first" : "Iniciar puente antes";
        DirectLaunchCheck.Content = en ? "Direct .exe (skip CA launcher)" : "Directo .exe (evitar aviso mod)";
        ViewSoulButton.Content = en ? "View soul.md" : "Ver soul.md";
        AllowCloudCheck.Content = s.AllowCloudLabel;
        SendButton.Content = s.SendButton;
        RefreshModelsButton.ToolTip = s.RefreshModelsTooltip;
        HealthButton.Content = s.RefreshHealthButton;
        LocalServersTitle.Text = s.LocalServersTitle;
        OllamaUrlLabel.Text = s.OllamaUrlLabel;
        LmStudioUrlLabel.Text = s.LmStudioUrlLabel;
        SaveUrlsButton.Content = s.SaveUrlsButton;
        SaveKeyButton.Content = s.SaveKeyButton;
        DeleteKeyButton.Content = s.DeleteKeyButton;
        DetectGamesButton.Content = s.DetectGamesButton;
        ExportStagingButton.Content = s.ExportStagingButton;
        PackRome2Button.Content = en ? "Build Rome II .pack" : "Generar .pack Rome II";
        InstallRome2Button.Content = en ? "Install Rome II mod" : "Instalar mod Rome II";
        UninstallRome2Button.Content = en ? "Restore Rome II" : "Restaurar Rome II";
        CheckTwaseButton.Content = en ? "Check Attila TWASE" : "Comprobar Attila TWASE";
        ModFeaturesTitle.Text = en
            ? "Integrated Mod Modules (saved live to twai_rome2_config.txt)"
            : "Módulos integrados del mod (guardado en vivo en twai_rome2_config.txt)";
        FeatPlannerCheck.Content = en ? "Spatial Map & Multi-Turn Planner" : "Mapa Espacial y Planificador Multiturno";
        FeatExtenderCheck.Content = en ? "Bidirectional Bridge & ACKs" : "Puente Bidireccional, Snapshot y ACKs";
        FeatDiplomacyCheck.Content = en ? "Living Diplomacy, Inbox & Promises" : "Diplomacia Viva, Buzón y Promesas";
        FeatConsoleCheck.Content = en ? "Safe Sandbox Console" : "Consola Sandbox Segura";
        FeatBattleCheck.Content = en ? "Battles Module (L1 + L3 Advisor/Voice)" : "Módulo de Batallas (N1 + N3 Asesor/Voz)";
        FeatBattleLevel2Check.Content = en ? "Battle Tactical Control L2 (Live VM)" : "Control Táctico Batalla N2 (VM Real)";
        UpdateBridgeButtonLabel();
        RefreshMemoryButton.Content = s.RefreshMemoryButton;
        ApiKeyPrompt.Text = s.ApiKeyPlaceholder;
        ByokNotice.Text = s.ByokNotice;
        SinglePlayerNotice.Text = s.SinglePlayerNotice;
        StatusText.Text = s.ReadyStatus;
        DiagnosticsOutput.Text = _controller.GetDiagnosticsSummary(_language);
        UpdateHeroBanner();
    }

    private void UpdateHeroBanner()
    {
        if (HeroBannerImage is null)
        {
            return;
        }

        var game = SelectedGame();
        var adapter = DefaultAdapters.All.First(a => a.Game == game);
        var caps = adapter.Capabilities;
        var en = _language == ContentLanguage.En;

        HeroEyebrow.Text = en ? "ACTIVE CAMPAIGN ADAPTER" : "ADAPTADOR DE CAMPAÑA ACTIVO";
        HeroGameTitle.Text = caps.DisplayName;
        HeroEngineBadge.Text = caps.EngineProfile;
        HeroCampaignBadge.Text = CampaignCombo.SelectedItem is NamedOption campaignOpt ? campaignOpt.DisplayName : "—";
        HeroModeBadge.Text = caps.SupportsInGameActionProposals
            ? (en ? "Diplomacy + Actions" : "Diplomacia + Acciones")
            : (en ? "Advisor / Narrative Only" : "Solo Consejero / Narrativo");

        var modelText = string.IsNullOrWhiteSpace(ModelCombo.Text) ? "—" : ModelCombo.Text.Trim();
        HeroModelBadge.Text = $"{SelectedProviderId()} / {modelText}";

        var assetName = game switch
        {
            GameId.Warhammer3 => "warhammer3.jpg",
            GameId.Rome2 => "rome2.jpg",
            GameId.Shogun2 => "shogun2.jpg",
            GameId.Attila => "attila.jpg",
            GameId.ThreeKingdoms => "threekingdoms.jpg",
            GameId.TroyPharaoh => "troypharaoh.jpg",
            _ => "rome2.jpg"
        };

        try
        {
            var uri = new Uri($"pack://application:,,,/Assets/Banners/{assetName}", UriKind.Absolute);
            HeroBannerImage.Source = new BitmapImage(uri);
        }
        catch (Exception)
        {
            HeroBannerImage.Source = null;
        }
    }

    private void OnNavChanged(object sender, RoutedEventArgs e)
    {
        if (PanelChat is null || sender is not RadioButton rb || rb.Tag is not string tag)
        {
            return;
        }

        PanelChat.Visibility = tag == "chat" ? Visibility.Visible : Visibility.Collapsed;
        PanelBattle.Visibility = tag == "battle" ? Visibility.Visible : Visibility.Collapsed;
        PanelInbox.Visibility = tag == "inbox" ? Visibility.Visible : Visibility.Collapsed;
        PanelConsole.Visibility = tag == "console" ? Visibility.Visible : Visibility.Collapsed;
        PanelProviders.Visibility = tag == "providers" ? Visibility.Visible : Visibility.Collapsed;
        PanelGames.Visibility = tag == "games" ? Visibility.Visible : Visibility.Collapsed;
        PanelMemory.Visibility = tag == "memory" ? Visibility.Visible : Visibility.Collapsed;
        PanelDiagnostics.Visibility = tag == "diagnostics" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnRefreshInboxClick(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame();
        var inbox = _controller.GetInbox(game);
        var promises = _controller.GetPromises(game);
        var plans = _controller.GetStrategicPlans(game);
        var en = _language == ContentLanguage.En;

        var lines = new List<string>
        {
            en ? $"=== PROACTIVE INBOX ({inbox.Count}) ===" : $"=== BUZÓN PROACTIVO ({inbox.Count}) ==="
        };
        if (inbox.Count == 0)
        {
            lines.Add(en ? "(No messages yet)" : "(Sin mensajes aún)");
        }
        else
        {
            lines.AddRange(inbox.Select(m => $"[{m.Status}] ({m.Kind}) {m.Id} — {m.Subject}\n  {m.SenderFaction} -> {m.RecipientFaction}: {m.Body}"));
        }

        lines.Add(string.Empty);
        lines.Add(en ? $"=== DIPLOMATIC PROMISES ({promises.Count}) ===" : $"=== PROMESAS DIPLOMÁTICAS ({promises.Count}) ===");
        if (promises.Count == 0)
        {
            lines.Add(en ? "(No promises tracked yet)" : "(Sin promesas registradas)");
        }
        else
        {
            lines.AddRange(promises.Select(p => $"[{p.Status}] {p.Id} | {p.Kind} {p.FromFaction}->{p.ToFaction} (T{p.PromisedTurn}-T{p.ExpiresTurn}): {p.Summary}"));
        }

        lines.Add(string.Empty);
        lines.Add(en ? $"=== STRATEGIC PLANS — MIT PATTERN ({plans.Count}) ===" : $"=== PLANES ESTRATÉGICOS — PATRÓN MIT ({plans.Count}) ===");
        if (plans.Count == 0)
        {
            lines.Add(en ? "(No active plans yet)" : "(Sin planes activos aún)");
        }
        else
        {
            lines.AddRange(plans.Select(p => TWAIHub.Core.StrategicPlanner.FormatSummary(p, _language)));
        }

        InboxOutput.Text = string.Join(Environment.NewLine, lines);
    }

    private void OnMarkInboxReadClick(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame();
        _controller.MarkAllInboxRead(game);
        OnRefreshInboxClick(sender, e);
        StatusText.Text = _language == ContentLanguage.En
            ? "All inbox messages marked as read."
            : "Todos los mensajes del buzón marcados como leídos.";
    }

    private async void OnQuickConsoleClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string cmd)
        {
            return;
        }

        var res = await _controller.RunConsoleCommandAsync(cmd, SelectedGame(), _language, CancellationToken.None);
        ConsoleOutput.AppendText($"> {cmd}{Environment.NewLine}{res.Output}{Environment.NewLine}{Environment.NewLine}");
        StatusText.Text = res.Success ? "Console OK." : "Console rejected.";
    }

    private void OnCheckTwaseClick(object sender, RoutedEventArgs e)
    {
        var result = StudioController.CheckAttilaTwase();
        GamesOutput.Text = $"AttilaFound={result.AttilaFound} | TwaseInstalled={result.TwaseInstalled}{Environment.NewLine}" +
                           $"Path={result.AttilaPath ?? "none"}{Environment.NewLine}" +
                           $"Artifact={result.TwaseArtifactPath ?? "none"}{Environment.NewLine}" +
                           $"{result.Notes}";
        StatusText.Text = result.Notes;
    }

    private async void OnRunConsoleClick(object sender, RoutedEventArgs e)
    {
        var cmd = ConsoleInputBox.Text;
        if (string.IsNullOrWhiteSpace(cmd))
        {
            return;
        }

        ConsoleInputBox.Clear();
        var res = await _controller.RunConsoleCommandAsync(cmd, SelectedGame(), _language, CancellationToken.None);
        ConsoleOutput.AppendText($"> {cmd}{Environment.NewLine}{res.Output}{Environment.NewLine}{Environment.NewLine}");
        StatusText.Text = res.Success ? "Console OK." : "Console rejected.";
    }

    private void RefreshGameScopedSelectors(bool restoreSaved = false)
    {
        var prevUpdating = _updatingSelectors;
        _updatingSelectors = true;
        try
        {
            var game = SelectedGame();
            var en = _language == ContentLanguage.En;

            var campaigns = StudioController.GetCampaignsForGame(game)
                .Select(c => new NamedOption(c.Id, c.GetDisplayName(_language)))
                .ToList();
            CampaignCombo.ItemsSource = campaigns;
            var preferredCampaign = restoreSaved ? _controller.Settings.SelectedCampaignId : null;
            SelectOptionById(CampaignCombo, preferredCampaign);

            var strategies = _controller.GetStrategyOptionsForLeader(null)
                .Select(st => new NamedOption(st.Id, en ? st.DisplayNameEn : st.DisplayNameEs))
                .ToList();
            StrategyCombo.ItemsSource = strategies;

            RefreshCampaignScopedSelectors(
                restoreSaved ? _controller.Settings.SelectedFactionId : null,
                restoreSaved ? _controller.Settings.SelectedPersonaId : null,
                restoreSaved ? _controller.Settings.SelectedStrategyId : null);

            GameCapabilitiesText.Text = StudioController.GetCapabilitiesSummary(game, _language);
            UpdateGameScopedButtons(game);
            UpdateCombinedPersonaPreview();
            UpdateHeroBanner();
        }
        finally
        {
            _updatingSelectors = prevUpdating;
        }
    }

    private void UpdateGameScopedButtons(GameId game)
    {
        var isRome2 = game == GameId.Rome2 ? Visibility.Visible : Visibility.Collapsed;
        var isAttila = game == GameId.Attila ? Visibility.Visible : Visibility.Collapsed;

        PackRome2Button.Visibility = isRome2;
        InstallRome2Button.Visibility = isRome2;
        UninstallRome2Button.Visibility = isRome2;
        ToggleRome2BridgeButton.Visibility = isRome2;
        CheckTwaseButton.Visibility = isAttila;
    }

    private void LoadModFeatureCheckboxes()
    {
        var prev = _updatingSelectors;
        _updatingSelectors = true;
        try
        {
            var cfg = _controller.Settings.ToModFeaturesConfig();
            FeatPlannerCheck.IsChecked = cfg.EnableSpatialPlanner;
            FeatExtenderCheck.IsChecked = cfg.EnableExtenderBridge;
            FeatDiplomacyCheck.IsChecked = cfg.EnableLivingDiplomacy;
            FeatConsoleCheck.IsChecked = cfg.EnableSafeConsole;
            FeatBattleCheck.IsChecked = cfg.EnableBattleMode;
            FeatBattleLevel2Check.IsChecked = cfg.EnableBattleLevel2;
        }
        finally
        {
            _updatingSelectors = prev;
        }
    }

    private void OnModFeatureChanged(object sender, RoutedEventArgs e)
    {
        if (_initializing || _updatingSelectors)
        {
            return;
        }

        var cfg = new ModFeaturesConfig(
            EnableSpatialPlanner: FeatPlannerCheck.IsChecked == true,
            EnableExtenderBridge: FeatExtenderCheck.IsChecked == true,
            EnableLivingDiplomacy: FeatDiplomacyCheck.IsChecked == true,
            EnableSafeConsole: FeatConsoleCheck.IsChecked == true,
            EnableBattleMode: FeatBattleCheck.IsChecked == true,
            EnableBattleLevel2: FeatBattleLevel2Check.IsChecked == true);
        _controller.UpdateModFeatures(cfg);
        var en = _language == ContentLanguage.En;
        StatusText.Text = en
            ? "Integrated mod features updated (synced with twai_rome2_config.txt)."
            : "Módulos integrados actualizados (sincronizados con twai_rome2_config.txt).";
    }

    private void RefreshCampaignScopedSelectors(
        string? preferredFactionId = null,
        string? preferredPersonaId = null,
        string? preferredStrategyId = null)
    {
        var game = SelectedGame();
        var campaignId = SelectedCampaignId();
        var en = _language == ContentLanguage.En;

        var factions = StudioController.GetFactionsForGame(game, campaignId)
            .Select(f => new NamedOption(f.Id, f.GetDisplayName(_language)))
            .ToList();
        FactionCombo.ItemsSource = factions;
        SelectOptionById(FactionCombo, preferredFactionId);

        var leaders = _controller.GetLeadersForCampaign(game, campaignId)
            .Select(p => new NamedOption(p.Id, en ? p.DisplayNameEn : p.DisplayNameEs))
            .ToList();
        PersonaCombo.ItemsSource = leaders;

        var selectedFactionOpt = StudioController.GetFactionsForGame(game, campaignId)
            .FirstOrDefault(f => string.Equals(f.Id, SelectedFactionId(), StringComparison.OrdinalIgnoreCase));

        var resolvedPersona = !string.IsNullOrWhiteSpace(preferredPersonaId) &&
                              leaders.Any(l => string.Equals(l.Id, preferredPersonaId, StringComparison.OrdinalIgnoreCase))
            ? preferredPersonaId
            : selectedFactionOpt?.DefaultPersonaId;
        SelectOptionById(PersonaCombo, resolvedPersona);

        RefreshStrategyOptionsForLeader(PersonaCombo.SelectedValue as string, preferredStrategyId);

        UpdateCombinedPersonaPreview();
        UpdateHeroBanner();
    }

    // Populates StrategyCombo with 5 choices: the leader's signature character trait (default) + the 4 base strategies.
    private void RefreshStrategyOptionsForLeader(string? leaderId, string? preferredStrategyId = null)
    {
        var en = _language == ContentLanguage.En;
        var options = _controller.GetStrategyOptionsForLeader(leaderId)
            .Select(st => new NamedOption(st.Id, en ? st.DisplayNameEn : st.DisplayNameEs))
            .ToList();
        StrategyCombo.ItemsSource = options;

        var defaultId = !string.IsNullOrWhiteSpace(preferredStrategyId) &&
                        options.Any(o => string.Equals(o.Id, preferredStrategyId, StringComparison.OrdinalIgnoreCase))
            ? preferredStrategyId
            : (!string.IsNullOrWhiteSpace(leaderId) &&
               options.Any(o => string.Equals(o.Id, TWAIHub.Core.FactionPersonaRegistry.GetCharacterTraitStrategyId(leaderId), StringComparison.OrdinalIgnoreCase))
                ? TWAIHub.Core.FactionPersonaRegistry.GetCharacterTraitStrategyId(leaderId)
                : options.FirstOrDefault()?.Id);
        SelectOptionById(StrategyCombo, defaultId);
    }

    private void OnViewSoulClick(object sender, RoutedEventArgs e)
    {
        var en = _language == ContentLanguage.En;
        var leaderId = PersonaCombo.SelectedValue as string;
        var strategyId = SelectedStrategyId();
        var soul = _controller.ComposePersonaPrompt(leaderId, strategyId, _language)
                   ?? (en ? "(No persona selected)" : "(Sin personalidad seleccionada)");

        var modal = new Window
        {
            Title = en ? "Character Soul Prompt (soul.md)" : "Perfil del Personaje (soul.md)",
            Width = 680,
            Height = 520,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            Background = (System.Windows.Media.Brush)FindResource("BgObsidianBrush"),
            Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush")
        };

        var layout = new DockPanel { Margin = new Thickness(16) };
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var copyBtn = new Button { Content = en ? "Copy prompt" : "Copiar prompt", Style = (Style)FindResource("GoldButton"), Margin = new Thickness(0, 0, 8, 0) };
        copyBtn.Click += (_, _) =>
        {
            Clipboard.SetText(soul);
            StatusText.Text = en ? "soul.md copied to clipboard." : "soul.md copiado al portapapeles.";
        };
        var closeBtn = new Button { Content = en ? "Close" : "Cerrar", Style = (Style)FindResource("SlateButton") };
        closeBtn.Click += (_, _) => modal.Close();
        footer.Children.Add(copyBtn);
        footer.Children.Add(closeBtn);
        DockPanel.SetDock(footer, Dock.Bottom);
        layout.Children.Add(footer);

        var viewer = new TextBox
        {
            Text = soul,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalContentAlignment = VerticalAlignment.Top,
            FontFamily = (System.Windows.Media.FontFamily)FindResource("MonoFont"),
            FontSize = 12.5,
            Padding = new Thickness(12)
        };
        layout.Children.Add(viewer);
        modal.Content = layout;
        modal.ShowDialog();
    }

    private async void OnLaunchGameClick(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame();
        var en = _language == ContentLanguage.En;

        if (AutoBridgeCheck.IsChecked == true && game == GameId.Rome2 &&
            (_bridgeCts is null || _bridgeCts.IsCancellationRequested))
        {
            var model = ModelCombo.Text?.Trim() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(model))
            {
                _ = StartRome2BridgeAsync();
                await Task.Delay(250);
            }
            else
            {
                StatusText.Text = en
                    ? "Launching game without bridge (select a model first to auto-start it)."
                    : "Iniciando juego sin puente (selecciona un modelo primero para arrancarlo automáticamente).";
            }
        }

        var preferSteamUri = DirectLaunchCheck.IsChecked != true;
        var result = StudioController.LaunchGame(game, _language, preferSteamUri);
        StatusText.Text = result.Detail;
        GamesOutput.AppendText($"{Environment.NewLine}[Launch] {result.Detail}{Environment.NewLine}");
    }

    private static void SelectOptionById(ComboBox combo, string? id)
    {
        if (combo.ItemsSource is not IList<NamedOption> options || options.Count == 0)
        {
            combo.SelectedIndex = -1;
            return;
        }

        if (!string.IsNullOrWhiteSpace(id))
        {
            var match = options.FirstOrDefault(o => string.Equals(o.Id, id, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                combo.SelectedItem = match;
                return;
            }
        }

        combo.SelectedIndex = 0;
    }

    private void UpdateCombinedPersonaPreview()
    {
        if (CombinedPersonaPreview is null)
        {
            return;
        }

        var en = _language == ContentLanguage.En;
        var leaderText = PersonaCombo.SelectedItem is NamedOption lo ? lo.DisplayName : "—";
        var stratText = StrategyCombo.SelectedItem is NamedOption so ? so.DisplayName : "—";
        CombinedPersonaPreview.Text = en
            ? $"Active profile: {leaderText}  +  {stratText}"
            : $"Perfil activo: {leaderText}  +  {stratText}";
    }

    private async Task RefreshModelsAsync()
    {
        var s = StudioLocalization.For(_language);
        var providerId = SelectedProviderId();

        _modelsCts?.Cancel();
        _modelsCts?.Dispose();
        _modelsCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var ct = _modelsCts.Token;

        StatusText.Text = s.LoadingModelsStatus;
        try
        {
            var models = await _controller.LoadModelsAsync(providerId, ct);
            var ids = models.Select(m => m.Id).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var previous = ModelCombo.Text;

            ModelCombo.ItemsSource = ids;
            if (!string.IsNullOrWhiteSpace(previous) && ids.Contains(previous, StringComparer.OrdinalIgnoreCase))
            {
                ModelCombo.SelectedItem = ids.First(i => i.Equals(previous, StringComparison.OrdinalIgnoreCase));
            }
            else if (!string.IsNullOrWhiteSpace(_controller.Settings.SelectedModelId) &&
                     ids.Contains(_controller.Settings.SelectedModelId, StringComparer.OrdinalIgnoreCase))
            {
                ModelCombo.SelectedItem = ids.First(i => i.Equals(_controller.Settings.SelectedModelId, StringComparison.OrdinalIgnoreCase));
            }
            else if (ids.Count > 0)
            {
                ModelCombo.SelectedIndex = 0;
            }

            if (ModelCombo.SelectedItem is string chosen && !string.IsNullOrWhiteSpace(chosen))
            {
                _controller.UpdateSelection(SelectedGame(), SelectedProviderId(), chosen, _language);
            }

            UpdateHeroBanner();
            StatusText.Text = string.Format(CultureInfo.InvariantCulture, s.ModelsLoadedStatusFormat, ids.Count, providerId);
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer refresh.
        }
        catch (Exception ex)
        {
            ModelCombo.ItemsSource = Array.Empty<string>();
            UpdateHeroBanner();
            StatusText.Text = string.Format(CultureInfo.InvariantCulture, s.ModelsFailedStatusFormat, providerId, ex.Message);
        }
    }

    private GameId SelectedGame() =>
        (GameId)(GameCombo.SelectedItem ?? GameId.Rome2);

    private string SelectedProviderId() =>
        ProviderCombo.SelectedItem as string ?? "lmstudio";

    private string? SelectedCampaignId() =>
        CampaignCombo.SelectedItem is NamedOption option ? option.Id : null;

    private string? SelectedStrategyId() =>
        StrategyCombo.SelectedItem is NamedOption option ? option.Id : null;

    private string SelectedFactionId()
    {
        if (FactionCombo.SelectedItem is NamedOption option)
        {
            return option.Id;
        }

        return string.IsNullOrWhiteSpace(FactionCombo.Text) ? "target" : FactionCombo.Text.Trim();
    }

    private SessionPlayMode SelectedPlayMode() =>
        PlayModeCombo.SelectedValue is string id && Enum.TryParse<SessionPlayMode>(id, true, out var m)
            ? m
            : SessionPlayMode.Campaign;

    private AiAlignmentRole SelectedAiRole() =>
        AiRoleCombo.SelectedValue is string id && Enum.TryParse<AiAlignmentRole>(id, true, out var r)
            ? r
            : AiAlignmentRole.Ally;

    private VoiceProviderKind SelectedVoiceProvider() =>
        VoiceProviderCombo.SelectedValue is string id && Enum.TryParse<VoiceProviderKind>(id, true, out var v)
            ? v
            : VoiceProviderKind.None;

    private void PopulateModeRoleVoiceSelectors(bool restoreSaved)
    {
        var prev = _updatingSelectors;
        _updatingSelectors = true;
        try
        {
            var en = _language == ContentLanguage.En;
            var curMode = restoreSaved ? _controller.Settings.PlayMode : SelectedPlayMode();
            var curRole = restoreSaved ? _controller.Settings.AiRole : SelectedAiRole();
            var curVoiceProv = restoreSaved ? _controller.Settings.VoiceProvider : SelectedVoiceProvider();
            var curVoiceSel = restoreSaved ? _controller.Settings.VoiceSelection : VoiceSelectionCombo.Text;

            PlayModeCombo.ItemsSource = new List<NamedOption>
            {
                new(nameof(SessionPlayMode.Campaign), en ? "Campaign" : "Campaña"),
                new(nameof(SessionPlayMode.Battle), en ? "Battles (L1–L3)" : "Batallas (N1–N3)")
            };
            SelectOptionById(PlayModeCombo, curMode.ToString());

            AiRoleCombo.ItemsSource = new List<NamedOption>
            {
                new(nameof(AiAlignmentRole.Ally), en ? "Ally (Guides You)" : "Aliada (Te guía)"),
                new(nameof(AiAlignmentRole.Enemy), en ? "Enemy (Stealth AI)" : "Enemiga (Sigilosa)")
            };
            SelectOptionById(AiRoleCombo, curRole.ToString());

            VoiceProviderCombo.ItemsSource = new List<NamedOption>
            {
                new(nameof(VoiceProviderKind.None), en ? "Silent (Off)" : "Sin voz (Silencio)"),
                new(nameof(VoiceProviderKind.WindowsNative), en ? "Windows Native (SAPI)" : "Síntesis nativa Windows"),
                new(nameof(VoiceProviderKind.LocalAiModel), en ? "Local AI Model (e.g. Erika)" : "Modelo IA local (ej. Erika)"),
                new(nameof(VoiceProviderKind.LocalVoicePack), en ? "Local Voice Pack (voices/)" : "Set de voz local (voices/)")
            };
            SelectOptionById(VoiceProviderCombo, curVoiceProv.ToString());
            RefreshVoiceSelectionList(curVoiceSel);
        }
        finally
        {
            _updatingSelectors = prev;
        }
    }

    private void RefreshVoiceSelectionList(string? preferredVoice = null)
    {
        var kind = SelectedVoiceProvider();
        var loadedModels = ModelCombo.ItemsSource as IEnumerable<string>;
        var voices = _controller.GetAvailableVoices(kind, loadedModels);
        VoiceSelectionCombo.ItemsSource = voices;
        if (!string.IsNullOrWhiteSpace(preferredVoice))
        {
            VoiceSelectionCombo.Text = preferredVoice;
        }
        else if (voices.Count > 0)
        {
            VoiceSelectionCombo.SelectedIndex = 0;
        }
        else
        {
            VoiceSelectionCombo.Text = string.Empty;
        }
    }

    private void OnPlayModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingSelectors) return;
        var mode = SelectedPlayMode();
        if (mode == SessionPlayMode.Battle)
        {
            NavBattle.IsChecked = true;
        }
        else
        {
            NavChat.IsChecked = true;
        }

        PersistCurrentSelection();
        UpdateMonitorHeader();
    }

    private void OnAiRoleChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingSelectors) return;
        PersistCurrentSelection();
        UpdateMonitorHeader();
    }

    private void OnVoiceProviderChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingSelectors) return;
        RefreshVoiceSelectionList(null);
        PersistCurrentSelection();
    }

    private void OnVoiceSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingSelectors) return;
        PersistCurrentSelection();
    }

    private void OnPinFactionAssignmentClick(object sender, RoutedEventArgs e)
    {
        var assignment = new FactionAiAssignment(
            SelectedGame(),
            SelectedFactionId(),
            SelectedAiRole(),
            PersonaCombo.SelectedValue as string,
            SelectedStrategyId(),
            SelectedProviderId(),
            ModelCombo.Text?.Trim());
        _controller.FactionRouter.UpsertAssignment(assignment);
        var en = _language == ContentLanguage.En;
        StatusText.Text = en
            ? $"Live assignment updated: {assignment.FactionId} ({assignment.Role}) -> {assignment.LeaderPersonaId ?? "default"} / {assignment.ModelId ?? "?"}"
            : $"Asignación en vivo actualizada: {assignment.FactionId} ({assignment.Role}) -> {assignment.LeaderPersonaId ?? "defecto"} / {assignment.ModelId ?? "?"}";
        UpdateMonitorHeader();
    }

    private async void OnTestVoiceClick(object sender, RoutedEventArgs e)
    {
        PersistCurrentSelection();
        var en = _language == ContentLanguage.En;
        var sample = en
            ? "General, the legions stand ready on the ridge."
            : "General, las legiones están formadas en la colina y aguardan vuestras órdenes.";
        var res = await _controller.SpeakIfAllowedAsync(sample, SelectedAiRole(), CancellationToken.None);
        StatusText.Text = $"{(res.Spoke ? "Voice OK" : "Voice silent")}: {res.Detail}";
    }

    private void OnOpenMonitorClick(object sender, RoutedEventArgs e)
    {
        if (_monitorWindow is not null && _monitorWindow.IsVisible)
        {
            _monitorWindow.Activate();
            return;
        }

        _monitorWindow = new BattleMonitorWindow(SendStaffOrderFromAnySurfaceAsync, _language);
        _monitorWindow.Closed += (_, _) => _monitorWindow = null;
        UpdateMonitorHeader();
        _monitorWindow.Show();
    }

    private void UpdateMonitorHeader()
    {
        if (_monitorWindow is null) return;
        var en = _language == ContentLanguage.En;
        var mode = SelectedPlayMode();
        var role = SelectedAiRole();
        _monitorWindow.UpdateHeader(
            $"{SelectedGame()} — {mode} ({role})",
            en
                ? $"Faction: {SelectedFactionId()} | Model: {ModelCombo.Text} | Voice: {SelectedVoiceProvider()}"
                : $"Facción: {SelectedFactionId()} | Modelo: {ModelCombo.Text} | Voz: {SelectedVoiceProvider()}");
    }

    private void OnCheckBattleProbeClick(object sender, RoutedEventArgs e)
    {
        var probe = StudioController.ReadRome2BattleProbe();
        var en = _language == ContentLanguage.En;
        if (probe is null)
        {
            BattleDebugOutput.AppendText((en
                ? "[PROBE] twai_rome2_battle_probe.json not found yet. Enter any custom or campaign battle in Rome II to run the Level 2 probe."
                : "[SONDA] Aún no existe twai_rome2_battle_probe.json. Entra en cualquier batalla personalizada o de campaña en Rome II para ejecutar la sonda Nivel 2.") + Environment.NewLine + Environment.NewLine);
            return;
        }

        var level2Ready = probe.HasEmpireBattle && probe.HasScriptAiPlanner;
        BattleDebugOutput.AppendText(
            $"[PROBE v{probe.Version}] GameMode={probe.GameMode} | ioOpen={probe.IoOpen} | empire_battle={probe.HasEmpireBattle} | battle_manager={probe.HasBattleManager} | script_ai_planner={probe.HasScriptAiPlanner} | conditions={probe.HasConditions} | effect={probe.HasEffect} | Level2DirectReady={level2Ready}{Environment.NewLine}Notes: {probe.RawNotes}{Environment.NewLine}{Environment.NewLine}");
    }

    private void OnRefreshBattleDebugClick(object sender, RoutedEventArgs e)
    {
        var entries = _controller.GetBattleDebugLog(SelectedGame());
        if (entries.Count == 0)
        {
            BattleDebugOutput.Text = _language == ContentLanguage.En ? "(No battle debug entries yet)" : "(Sin registros de debug de batalla aún)";
            return;
        }

        BattleDebugOutput.Text = string.Join(Environment.NewLine, entries.Select(x =>
            $"{x.TimestampUtc:HH:mm:ss} | [{x.Role}{(x.SpokeAloud ? "-VOICED" : "-SILENT")}] {x.EventType} | {x.FactionId} | {x.Directive} -> {x.Narrative}"));
    }

    private void OnShowMultiFactionClick(object sender, RoutedEventArgs e)
    {
        var all = _controller.FactionRouter.GetAll(SelectedGame());
        var en = _language == ContentLanguage.En;
        if (all.Count == 0)
        {
            BattleDebugOutput.AppendText((en
                ? "[MULTI-FACTION] No pinned overrides yet (using active selector dynamically for all factions)."
                : "[MULTIFACCIÓN] Sin asignaciones fijadas aún (se usa dinámicamente el selector activo).") + Environment.NewLine + Environment.NewLine);
            return;
        }

        var lines = all.Select(a => $"  {a.FactionId} | Role={a.Role} | Leader={a.LeaderPersonaId ?? "-"} | Strategy={a.StrategyId ?? "-"} | {a.ProviderId}/{a.ModelId}");
        BattleDebugOutput.AppendText($"[MULTI-FACTION ({all.Count})]{Environment.NewLine}{string.Join(Environment.NewLine, lines)}{Environment.NewLine}{Environment.NewLine}");
    }

    private async void OnSendBattleOrderClick(object sender, RoutedEventArgs e)
    {
        var order = BattleOrderInput.Text?.Trim();
        if (string.IsNullOrWhiteSpace(order)) return;
        BattleOrderInput.Clear();
        await SendStaffOrderFromAnySurfaceAsync(order);
    }

    private async Task SendStaffOrderFromAnySurfaceAsync(string order)
    {
        var model = ModelCombo.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(model))
        {
            StatusText.Text = _language == ContentLanguage.En ? "Select a model first." : "Selecciona un modelo primero.";
            return;
        }

        PersistCurrentSelection();
        var res = await _controller.SendBattleOrderAsync(
            SelectedGame(), SelectedFactionId(), order, SelectedAiRole(),
            SelectedProviderId(), model, AllowCloudCheck.IsChecked == true,
            PersonaCombo.SelectedValue as string, SelectedStrategyId(),
            _language, CancellationToken.None);

        if (SelectedGame() == GameId.Rome2 &&
            !string.Equals(res.DirectiveCode, "ADVISE_ONLY", StringComparison.OrdinalIgnoreCase))
        {
            var r2 = StudioController.DetectGames().FirstOrDefault(g => g.Game == GameId.Rome2);
            if (r2 is not null)
            {
                await new BattleLogTailer(r2.InstallPath, startAtEnd: true).AppendDirectiveAsync(res, CancellationToken.None);
            }
        }

        var tag = res.Role == AiAlignmentRole.Enemy ? "ENEMY-SILENT" : (res.ShouldSpeakAloud ? "ALLY-VOICED" : "ALLY-TEXT");
        var line = $"[{tag}] ({res.DirectiveCode}) {res.FactionId}: {res.NarrativeText}";
        BattleDebugOutput.AppendText($"> {order}{Environment.NewLine}{line}{Environment.NewLine}{Environment.NewLine}");
        _monitorWindow?.AppendEntry(line);
        StatusText.Text = $"{tag} | {res.DirectiveCode}";
    }

    private void PersistCurrentSelection() =>
        _controller.UpdateSelection(
            SelectedGame(),
            SelectedProviderId(),
            ModelCombo.Text,
            _language,
            SelectedCampaignId(),
            SelectedFactionId(),
            PersonaCombo.SelectedValue as string,
            SelectedStrategyId(),
            SelectedPlayMode(),
            SelectedAiRole(),
            SelectedVoiceProvider(),
            VoiceSelectionCombo.Text);

    private void OnGameChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingSelectors)
        {
            return;
        }

        RefreshGameScopedSelectors(restoreSaved: false);
        PersistCurrentSelection();
    }

    private void OnCampaignChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingSelectors)
        {
            return;
        }

        _updatingSelectors = true;
        try
        {
            RefreshCampaignScopedSelectors();
        }
        finally
        {
            _updatingSelectors = false;
        }

        PersistCurrentSelection();
    }

    private void OnFactionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingSelectors)
        {
            return;
        }

        var factionId = SelectedFactionId();
        var factionOpt = StudioController.GetFactionsForGame(SelectedGame(), SelectedCampaignId())
            .FirstOrDefault(f => string.Equals(f.Id, factionId, StringComparison.OrdinalIgnoreCase));

        if (factionOpt is not null)
        {
            _updatingSelectors = true;
            try
            {
                if (!string.IsNullOrWhiteSpace(factionOpt.DefaultPersonaId))
                {
                    SelectOptionById(PersonaCombo, factionOpt.DefaultPersonaId);
                }

                // Default to the selected character's signature 5th trait (user may switch to any of the 5 manually).
                RefreshStrategyOptionsForLeader(PersonaCombo.SelectedValue as string, preferredStrategyId: null);
            }
            finally
            {
                _updatingSelectors = false;
            }
        }

        UpdateCombinedPersonaPreview();
        PersistCurrentSelection();
    }

    private void OnPersonaChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingSelectors)
        {
            return;
        }

        if (PersonaCombo.SelectedValue is string leaderId)
        {
            var leader = _controller.Personas.Get(leaderId);
            _updatingSelectors = true;
            try
            {
                // Keep Faction synchronized bidirectionally with the chosen Leader in the active campaign.
                var campaignFactions = StudioController.GetFactionsForGame(SelectedGame(), SelectedCampaignId());
                var matchedFaction = campaignFactions.FirstOrDefault(f =>
                    !string.IsNullOrWhiteSpace(leader?.FactionId) &&
                    string.Equals(f.Id, leader.FactionId, StringComparison.OrdinalIgnoreCase))
                    ?? campaignFactions.FirstOrDefault(f =>
                    string.Equals(f.DefaultPersonaId, leaderId, StringComparison.OrdinalIgnoreCase));

                if (matchedFaction is not null)
                {
                    SelectOptionById(FactionCombo, matchedFaction.Id);
                }

                // Default to this character's signature 5th trait (user may override to any of the 5).
                RefreshStrategyOptionsForLeader(leaderId, preferredStrategyId: null);
            }
            finally
            {
                _updatingSelectors = false;
            }
        }

        UpdateCombinedPersonaPreview();
        PersistCurrentSelection();
    }

    private void OnStrategyChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingSelectors)
        {
            return;
        }

        UpdateCombinedPersonaPreview();
        PersistCurrentSelection();
    }

    private async void OnProviderChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        _controller.UpdateSelection(SelectedGame(), SelectedProviderId(), ModelCombo.Text, _language);
        UpdateHeroBanner();
        await RefreshModelsAsync();
    }

    private void OnModelChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        var model = ModelCombo.SelectedItem as string ?? ModelCombo.Text;
        if (!string.IsNullOrWhiteSpace(model))
        {
            _controller.UpdateSelection(SelectedGame(), SelectedProviderId(), model.Trim(), _language);
        }

        UpdateHeroBanner();
    }

    private void OnModelLostFocus(object sender, RoutedEventArgs e)
    {
        if (_initializing || string.IsNullOrWhiteSpace(ModelCombo.Text))
        {
            return;
        }

        _controller.UpdateSelection(SelectedGame(), SelectedProviderId(), ModelCombo.Text.Trim(), _language);
        UpdateHeroBanner();
    }

    private async void OnRefreshModelsClick(object sender, RoutedEventArgs e) =>
        await RefreshModelsAsync();

    private void OnToggleLanguage(object sender, RoutedEventArgs e)
    {
        _language = _language == ContentLanguage.Es ? ContentLanguage.En : ContentLanguage.Es;
        var prevCampaign = SelectedCampaignId();
        var prevFaction = SelectedFactionId();
        var prevPersona = PersonaCombo.SelectedValue as string;
        var prevStrategy = SelectedStrategyId();

        _updatingSelectors = true;
        try
        {
            ApplyLanguage();
            PopulateModeRoleVoiceSelectors(restoreSaved: false);
            var game = SelectedGame();
            CampaignCombo.ItemsSource = StudioController.GetCampaignsForGame(game)
                .Select(c => new NamedOption(c.Id, c.GetDisplayName(_language))).ToList();
            SelectOptionById(CampaignCombo, prevCampaign);

            RefreshCampaignScopedSelectors(prevFaction, prevPersona, prevStrategy);
            GameCapabilitiesText.Text = StudioController.GetCapabilitiesSummary(game, _language);
        }
        finally
        {
            _updatingSelectors = false;
        }

        PersistCurrentSelection();
    }

    private async void OnSaveUrlsClick(object sender, RoutedEventArgs e)
    {
        var s = StudioLocalization.For(_language);
        try
        {
            _controller.UpdateLocalServerUrls(OllamaUrlBox.Text, LmStudioUrlBox.Text);
            OllamaUrlBox.Text = _controller.Settings.OllamaBaseUrl;
            LmStudioUrlBox.Text = _controller.Settings.LmStudioBaseUrl;
            DiagnosticsOutput.Text = _controller.GetDiagnosticsSummary(_language);
            StatusText.Text = s.UrlsSavedStatus;
            await RefreshModelsAsync();
        }
        catch (ArgumentException ex)
        {
            StatusText.Text = $"{s.InvalidUrlStatus} ({ex.Message})";
        }
    }

    private async void OnHealthClick(object sender, RoutedEventArgs e)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var lines = await _controller.CheckAllProvidersHealthAsync(cts.Token);
        HealthOutput.Text = string.Join(Environment.NewLine, lines);
    }

    private void OnSaveKeyClick(object sender, RoutedEventArgs e)
    {
        var s = StudioLocalization.For(_language);
        var provider = KeyProviderCombo.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(ApiKeyInput.Password))
        {
            return;
        }

        _controller.SaveApiKey(provider, ApiKeyInput.Password);
        ApiKeyInput.Clear();
        StatusText.Text = s.KeySavedStatus;
    }

    private void OnDeleteKeyClick(object sender, RoutedEventArgs e)
    {
        var s = StudioLocalization.For(_language);
        var provider = KeyProviderCombo.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(provider))
        {
            return;
        }

        _controller.DeleteApiKey(provider);
        StatusText.Text = s.KeyDeletedStatus;
    }

    private async void OnSendClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(PromptInputBox.Text))
        {
            return;
        }

        var game = SelectedGame();
        var provider = SelectedProviderId();
        var model = ModelCombo.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(model))
        {
            var s = StudioLocalization.For(_language);
            StatusText.Text = string.Format(CultureInfo.InvariantCulture, s.ModelsFailedStatusFormat, provider, "empty model id");
            return;
        }

        var persona = PersonaCombo.SelectedValue as string;
        var strategy = SelectedStrategyId();
        var campaign = SelectedCampaignId();
        var faction = SelectedFactionId();
        var allowCloud = AllowCloudCheck.IsChecked == true;
        var text = PromptInputBox.Text.Trim();
        PromptInputBox.Clear();

        PersistCurrentSelection();
        UpdateHeroBanner();

        var response = await _controller.SendDiplomacyAsync(
            game, provider, model, faction, text, persona, allowCloud, _language, CancellationToken.None, strategy, campaign);

        ChatOutput.AppendText($"[{response.Status}] ({response.ProposedAction}) {response.ReplyText}{Environment.NewLine}");
        StatusText.Text = $"{response.ProviderId ?? "none"}/{response.ModelId ?? "none"} | in={response.InputTokens?.ToString(CultureInfo.InvariantCulture) ?? "?"} out={response.OutputTokens?.ToString(CultureInfo.InvariantCulture) ?? "?"}";
    }

    private void OnDetectGamesClick(object sender, RoutedEventArgs e)
    {
        var s = StudioLocalization.For(_language);
        var games = StudioController.DetectGames();
        if (games.Count == 0)
        {
            GamesOutput.Text = s.NoGamesFound;
            return;
        }

        var lines = games.Select(g => $"{g.Game} | {g.DisplayName} | {g.InstallPath} | exe={g.ExecutableExists}").ToList();
        var r2 = games.FirstOrDefault(g => g.Game == GameId.Rome2);
        if (r2 is not null)
        {
            var overhauls = Rome2OverhaulDetector.Detect(r2.InstallPath);
            lines.Add(string.Empty);
            lines.Add(Rome2OverhaulDetector.FormatReport(overhauls, _language));
        }
        GamesOutput.Text = string.Join(Environment.NewLine, lines);
    }

    private async void OnExportStagingClick(object sender, RoutedEventArgs e)
    {
        var s = StudioLocalization.For(_language);
        var game = SelectedGame();
        var templateDir = Path.Combine(AppContext.BaseDirectory, "game-mods", game.ToString().ToLowerInvariant());
        var outDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TWAIHub",
            "staging",
            game.ToString().ToLowerInvariant());

        if (!Directory.Exists(templateDir))
        {
            GamesOutput.Text = $"Template directory not found: {templateDir}";
            return;
        }

        var manifest = await ModStagingExporter.ExportAsync(game, templateDir, outDir);
        GamesOutput.Text = $"{s.StagingDoneStatus}{Environment.NewLine}{outDir} ({manifest.Files.Count} files)";
        StatusText.Text = s.StagingDoneStatus;
    }

    private void OnPackRome2Click(object sender, RoutedEventArgs e)
    {
        var templateDir = Path.Combine(AppContext.BaseDirectory, "game-mods", "rome2");
        var packPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TWAIHub", "staging", "rome2", Rome2ModInstaller.PackFileName);

        try
        {
            Rome2ModInstaller.BuildPack(templateDir, packPath);
            var (header, entries) = Pfh4PackFile.ReadIndex(packPath);
            GamesOutput.Text = $"PFH4 OK: {packPath}{Environment.NewLine}Type={header.PackType} Files={entries.Count}{Environment.NewLine}" +
                               string.Join(Environment.NewLine, entries.Select(x => $"  {x.SizeBytes,6} B  {x.Path}"));
            StatusText.Text = _language == ContentLanguage.En ? "Rome II PFH4 pack built." : "Pack PFH4 de Rome II generado.";
        }
        catch (Exception ex)
        {
            GamesOutput.Text = ex.Message;
            StatusText.Text = ex.Message;
        }
    }

    private void OnInstallRome2Click(object sender, RoutedEventArgs e)
    {
        var detected = StudioController.DetectGames().FirstOrDefault(g => g.Game == GameId.Rome2);
        if (detected is null)
        {
            GamesOutput.Text = _language == ContentLanguage.En
                ? "Rome II installation not found."
                : "No se encontró la instalación de Rome II.";
            return;
        }

        var templateDir = Path.Combine(AppContext.BaseDirectory, "game-mods", "rome2");
        var localRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TWAIHub");
        var packPath = Path.Combine(localRoot, "staging", "rome2", Rome2ModInstaller.PackFileName);
        var backupDir = Path.Combine(localRoot, "backups", "rome2");
        var scriptsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "The Creative Assembly", "Rome2", "scripts");
        var dataDir = Path.Combine(detected.InstallPath, "data");

        try
        {
            // Always rebuild from the latest game-mods/rome2 templates so stale cached packs are never reinstalled.
            if (Directory.Exists(templateDir))
            {
                Rome2ModInstaller.BuildPack(templateDir, packPath);
            }

            var manifest = Rome2ModInstaller.Install(packPath, dataDir, scriptsDir, backupDir);
            GamesOutput.Text = _language == ContentLanguage.En
                ? $"Installed {manifest.PackFileName} to {manifest.DataDirectory}{Environment.NewLine}user.script.txt updated in {manifest.ScriptsDirectory}{Environment.NewLine}Backup: {backupDir}"
                : $"Instalado {manifest.PackFileName} en {manifest.DataDirectory}{Environment.NewLine}user.script.txt actualizado en {manifest.ScriptsDirectory}{Environment.NewLine}Respaldo: {backupDir}";
            StatusText.Text = _language == ContentLanguage.En ? "Rome II mod installed with backup." : "Mod de Rome II instalado con respaldo.";
        }
        catch (Exception ex)
        {
            GamesOutput.Text = ex.Message;
            StatusText.Text = ex.Message;
        }
    }

    private void OnUninstallRome2Click(object sender, RoutedEventArgs e)
    {
        var backupDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TWAIHub", "backups", "rome2");
        try
        {
            var restored = Rome2ModInstaller.Uninstall(backupDir);
            GamesOutput.Text = restored
                ? (_language == ContentLanguage.En ? "Rome II mod removed and user.script.txt restored." : "Mod de Rome II eliminado y user.script.txt restaurado.")
                : (_language == ContentLanguage.En ? "No backup found to restore." : "No se encontró respaldo para restaurar.");
            StatusText.Text = GamesOutput.Text;
        }
        catch (Exception ex)
        {
            GamesOutput.Text = ex.Message;
            StatusText.Text = ex.Message;
        }
    }

    private void UpdateBridgeButtonLabel()
    {
        var running = _bridgeCts is not null && !_bridgeCts.IsCancellationRequested;
        ToggleRome2BridgeButton.Content = running
            ? (_language == ContentLanguage.En ? "Stop Rome II bridge" : "Detener puente Rome II")
            : (_language == ContentLanguage.En ? "Start Rome II bridge" : "Iniciar puente Rome II");
    }

    private async void OnToggleRome2BridgeClick(object sender, RoutedEventArgs e)
    {
        if (_bridgeCts is not null && !_bridgeCts.IsCancellationRequested)
        {
            _bridgeCts.Cancel();
            _bridgeCts.Dispose();
            _bridgeCts = null;
            UpdateBridgeButtonLabel();
            StatusText.Text = _language == ContentLanguage.En ? "Rome II live bridge stopped." : "Puente en vivo de Rome II detenido.";
            return;
        }

        await StartRome2BridgeAsync();
    }

    private async Task StartRome2BridgeAsync()
    {
        var detected = StudioController.DetectGames().FirstOrDefault(g => g.Game == GameId.Rome2);
        if (detected is null)
        {
            GamesOutput.Text = _language == ContentLanguage.En
                ? "Rome II installation not found."
                : "No se encontró la instalación de Rome II.";
            return;
        }

        var model = ModelCombo.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(model))
        {
            StatusText.Text = _language == ContentLanguage.En
                ? "Select a model before starting the live bridge."
                : "Selecciona un modelo antes de iniciar el puente en vivo.";
            return;
        }

        _bridgeCts = new CancellationTokenSource();
        var ct = _bridgeCts.Token;
        UpdateBridgeButtonLabel();

        var writer = new Rome2CommandWriter(detected.InstallPath);
        var tailer = new ScriptLogTailer(writer.EventsPath, startAtEnd: true);
        var battleTailer = new BattleLogTailer(detected.InstallPath, startAtEnd: true);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var seenBattle = new HashSet<string>(StringComparer.Ordinal);
        var lastBattleEventAt = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
        StatusText.Text = _language == ContentLanguage.En
            ? $"Rome II campaign + battle bridge running ({SelectedProviderId()}/{model})."
            : $"Puente de campaña + batalla Rome II activo ({SelectedProviderId()}/{model}).";
        GamesOutput.Text = $"{StatusText.Text}{Environment.NewLine}Campaign: {writer.EventsPath}{Environment.NewLine}Battle: {battleTailer.BattleLogPath}{Environment.NewLine}Output: {writer.CommandsPath}";

        try
        {
            while (!ct.IsCancellationRequested)
            {
                // 1. Campaign events (dynamic multi-faction resolution + AI-vs-AI flood protection)
                var markers = tailer.ReadNewMarkers(_language);
                foreach (var marker in markers)
                {
                    if (ct.IsCancellationRequested || !seen.Add(marker.Request.MessageId))
                    {
                        continue;
                    }

                    var selectedFaction = SelectedFactionId();
                    var dynPlayer = _controller.FactionRouter.Resolve(marker.Request.Game, marker.Request.PlayerFaction);
                    var dynTarget = _controller.FactionRouter.Resolve(marker.Request.Game, marker.Request.TargetFaction);
                    var dyn = dynTarget ?? dynPlayer;

                    // Skip unrelated background AI-vs-AI diplomacy chatter so 20+ events/turn don't flood local/LM-Link servers.
                    var isRelevant =
                        marker.Request.Kind == BridgeRequestKind.CampaignBriefing ||
                        dyn is not null ||
                        string.Equals(marker.Request.PlayerFaction, marker.Request.TargetFaction, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrWhiteSpace(selectedFaction) &&
                         (string.Equals(marker.Request.PlayerFaction, selectedFaction, StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(marker.Request.TargetFaction, selectedFaction, StringComparison.OrdinalIgnoreCase)));
                    if (!isRelevant)
                    {
                        continue;
                    }

                    var liveProvider = dyn?.ProviderId ?? SelectedProviderId();
                    var liveModel = dyn?.ModelId ?? ModelCombo.Text?.Trim() ?? model;
                    var livePersona = dyn?.LeaderPersonaId ?? PersonaCombo.SelectedValue as string;
                    var liveStrategy = dyn?.StrategyId ?? SelectedStrategyId();
                    var liveCampaign = SelectedCampaignId();
                    var liveCloud = AllowCloudCheck.IsChecked == true;
                    var req = marker.Request with { Language = _language };

                    var resp = await _controller.SendDiplomacyAsync(
                        req.Game, liveProvider, liveModel, req.TargetFaction, req.PlayerMessage,
                        livePersona, liveCloud, _language, ct, liveStrategy, liveCampaign,
                        turnOverride: req.Turn,
                        contextSummaryOverride: req.ContextSummary,
                        playerFactionOverride: req.PlayerFaction);

                    if (resp.Status == BridgeStatus.Ok && _controller.Settings.EnableExtenderBridge)
                    {
                        await writer.AppendResponseCommandAsync(req, resp, ct);
                    }

                    ChatOutput.AppendText($"[{req.Game} {req.MessageId} -> {liveProvider}/{liveModel}] ({resp.ProposedAction}) {resp.ReplyText}{Environment.NewLine}");
                }

                // 2. Battle events (Level 1 + Level 2 probe + Ally voice / Enemy stealth debug)
                var battleEvents = _controller.Settings.EnableBattleMode ? battleTailer.ReadNewEvents() : [];
                foreach (var bev in battleEvents)
                {
                    if (ct.IsCancellationRequested || !seenBattle.Add(bev.EventId))
                    {
                        continue;
                    }

                    var nowUtc = DateTimeOffset.UtcNow;
                    if (lastBattleEventAt.TryGetValue(bev.EventType, out var prevUtc) && (nowUtc - prevUtc).TotalSeconds < 3)
                    {
                        continue;
                    }
                    lastBattleEventAt[bev.EventType] = nowUtc;

                    var dyn = _controller.FactionRouter.Resolve(bev.Game, bev.FactionId);
                    var liveRole = dyn?.Role ?? SelectedAiRole();
                    var liveProvider = dyn?.ProviderId ?? SelectedProviderId();
                    var liveModel = dyn?.ModelId ?? ModelCombo.Text?.Trim() ?? model;
                    var livePersona = dyn?.LeaderPersonaId ?? PersonaCombo.SelectedValue as string;
                    var liveStrategy = dyn?.StrategyId ?? SelectedStrategyId();
                    var liveCloud = AllowCloudCheck.IsChecked == true;

                    var bres = await _controller.HandleBattleEventAsync(
                        bev, liveRole, liveProvider, liveModel, liveCloud,
                        livePersona, liveStrategy, _language, ct);

                    if (!string.Equals(bres.DirectiveCode, "ADVISE_ONLY", StringComparison.OrdinalIgnoreCase))
                    {
                        await battleTailer.AppendDirectiveAsync(bres, ct);
                    }

                    var tag = bres.Role == AiAlignmentRole.Enemy ? "ENEMY-SILENT" : (bres.ShouldSpeakAloud ? "ALLY-VOICED" : "ALLY-TEXT");
                    var line = $"[{tag}] {bev.EventType} ({bres.DirectiveCode}): {bres.NarrativeText}";
                    BattleDebugOutput.AppendText(line + Environment.NewLine + Environment.NewLine);
                    _monitorWindow?.AppendEntry(line);
                }

                await Task.Delay(750, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Stopped cleanly by user.
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            GamesOutput.AppendText($"{Environment.NewLine}ERROR: {ex.Message}");
            _bridgeCts?.Dispose();
            _bridgeCts = null;
            UpdateBridgeButtonLabel();
        }
    }

    private void OnRefreshMemoryClick(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame();
        var usage = _controller.GetTokenUsage(game);
        var entries = _controller.GetRecentAudit(25);

        var lines = new List<string>
        {
            $"Usage ({game}): calls={usage.TotalCalls} in={usage.KnownInputTokens} out={usage.KnownOutputTokens} unknown={usage.CallsWithUnknownUsage}",
            "---"
        };
        lines.AddRange(entries.Select(a => $"{a.TimestampUtc:u} | {a.Game} | {a.Status} | {a.ErrorCode ?? "OK"} | {a.Summary}"));
        MemoryOutput.Text = string.Join(Environment.NewLine, lines);
    }
}
