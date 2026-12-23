using System.Text.Json;
using TWAIHub.Contracts;

namespace TWAIHub.Core;

public sealed class DiplomacyOrchestrator
{
    private readonly Dictionary<GameId, IGameAdapter> _adapters;
    private readonly ICampaignMemoryStore _memory;
    private readonly TokenBudgetTracker? _budget;
    private readonly TimeProvider _timeProvider;

    public DiplomacyOrchestrator(
        IEnumerable<IGameAdapter> adapters,
        ICampaignMemoryStore memory,
        TimeProvider? timeProvider = null,
        TokenBudgetTracker? budgetTracker = null)
    {
        ArgumentNullException.ThrowIfNull(adapters);
        ArgumentNullException.ThrowIfNull(memory);
        _adapters = adapters.ToDictionary(a => a.Game);
        _memory = memory;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _budget = budgetTracker;
    }

    public async Task<BridgeResponse> HandleAsync(
        BridgeRequest request,
        IAIProvider provider,
        string modelId,
        bool allowCloudTransmission,
        CancellationToken cancellationToken,
        string? factionPersona = null,
        ModFeaturesConfig? features = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);

        var activeFeatures = features ?? ModFeaturesConfig.AllEnabled;

        var en = request.Language == ContentLanguage.En;
        if (!string.Equals(request.ProtocolVersion, BridgeProtocol.CurrentVersion, StringComparison.Ordinal))
        {
            return Reject(
                request,
                "UNSUPPORTED_PROTOCOL",
                en ? $"Unsupported protocol version: {request.ProtocolVersion}" : $"Versión de protocolo no soportada: {request.ProtocolVersion}");
        }

        if (request.IsMultiplayer)
        {
            return Reject(
                request,
                "MULTIPLAYER_DISABLED",
                en ? "TW-AI-Hub is disabled in multiplayer campaigns to prevent desyncs." : "TW-AI-Hub está desactivado en campañas multijugador para evitar desyncs.");
        }

        if (provider.Environment == EnvironmentKind.Cloud && !allowCloudTransmission)
        {
            return Reject(
                request,
                "CLOUD_TRANSMISSION_DENIED",
                en ? "Sending data to cloud providers requires explicit consent." : "El envío a proveedores cloud requiere autorización explícita.");
        }

        if (!_adapters.TryGetValue(request.Game, out var adapter))
        {
            return Reject(
                request,
                "UNSUPPORTED_GAME",
                en ? $"No adapter registered for {request.Game}." : $"No hay adaptador registrado para {request.Game}.");
        }

        if (request.MaxOutputTokens is <= 0 or > 4096)
        {
            return Reject(
                request,
                "INVALID_MAX_TOKENS",
                en ? "MaxOutputTokens must be between 1 and 4096." : "MaxOutputTokens debe estar entre 1 y 4096.");
        }

        if (_budget is not null && !_budget.CanExecute(request.Game, request.CampaignId, request.MaxOutputTokens))
        {
            var budgetRejected = Reject(
                request,
                "TOKEN_BUDGET_EXCEEDED",
                en ? "Campaign token budget exceeded." : "Se ha superado el presupuesto de tokens de la campaña.");
            RecordAuditIfSqlite(request, budgetRejected, provider.Id, modelId);
            return budgetRejected;
        }

        var memories = _memory
            .GetRecent(request.Game, request.CampaignId, request.TargetFaction)
            .Select(m => $"[T{m.Turn}] {m.Summary}")
            .ToList();

        var brokenPromises = Array.Empty<DiplomaticPromise>();
        var extraContextParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(request.ContextSummary))
        {
            extraContextParts.Add(request.ContextSummary.Trim());
        }

        if (_memory is SqliteMemoryStore sqliteStore)
        {
            var isWarEvent = IsWarDeclarationText(request.ContextSummary);

            if (activeFeatures.EnableLivingDiplomacy)
            {
                var existingPromises = sqliteStore.GetPromises(request.Game, request.CampaignId, request.TargetFaction);

                // Auto-fulfill expired agreements when turns advance (clean-room Living Diplomacy equivalent).
                var fulfilled = DiplomacyNarrativeService.EvaluateExpirations(existingPromises, request.Turn);
                foreach (var f in fulfilled)
                {
                    sqliteStore.SavePromise(f);
                }

                if (fulfilled.Count > 0)
                {
                    existingPromises = sqliteStore.GetPromises(request.Game, request.CampaignId, request.TargetFaction);
                }

                if (isWarEvent)
                {
                    var newlyBroken = DiplomacyNarrativeService.EvaluateBreachesOnWar(
                        existingPromises, request.PlayerFaction, request.TargetFaction, request.Turn);
                    foreach (var b in newlyBroken)
                    {
                        sqliteStore.SavePromise(b);
                    }

                    brokenPromises = [.. newlyBroken];
                }

                var promiseBlock = DiplomacyNarrativeService.FormatPromisesForPrompt(existingPromises, request.Language);
                if (!string.IsNullOrWhiteSpace(promiseBlock))
                {
                    extraContextParts.Add(promiseBlock);
                }
            }

            if (activeFeatures.EnableSpatialPlanner)
            {
                // Mod #1 (MIT, JosipTheorem pattern): ensure a multi-turn plan exists and flag urgent/scheduled replans.
                var planner = new StrategicPlanner();
                var plan = sqliteStore.GetStrategicPlan(request.Game, request.CampaignId, request.TargetFaction);
                if (plan is null)
                {
                    plan = planner.CreateInitialPlan(
                        request.Game,
                        request.CampaignId,
                        request.TargetFaction,
                        en ? "Balanced" : "Equilibrada",
                        en ? "Safeguard territory, assess neighbors, and pursue durable agreements." : "Proteger territorio, evaluar vecinos y buscar acuerdos sostenibles.",
                        en ? ["Stabilize borders", "Evaluate trade ties"] : ["Estabilizar fronteras", "Evaluar pactos comerciales"],
                        request.Turn,
                        _timeProvider.GetUtcNow());
                }

                var urgentReason = brokenPromises.Length > 0
                    ? (en ? "Diplomatic promise broken." : "Promesa diplomática rota.")
                    : (isWarEvent ? (en ? "War declared." : "Guerra declarada.") : null);
                var updatedPlan = StrategicPlanner.FlagReplanIfNeeded(
                    plan,
                    request.Turn,
                    urgentReason,
                    _timeProvider.GetUtcNow());
                sqliteStore.SaveStrategicPlan(updatedPlan);
                extraContextParts.Add(StrategicPlanner.FormatSummary(updatedPlan, request.Language));
            }
        }

        // Mod #1 (MIT, JosipTheorem pattern): synthesize fog-of-war ASCII map when adapter supports spatial context and feature is enabled.
        var spatialSummary = request.SpatialSummary;
        if (activeFeatures.EnableSpatialPlanner && string.IsNullOrWhiteSpace(spatialSummary) && adapter.Capabilities.SupportsSpatialSummary)
        {
            var snapshot = SpatialContextExtractor.BuildFromRequest(request);
            spatialSummary = SpatialAsciiMapBuilder.Render(snapshot, request.Language);
        }

        var enrichedRequest = request with
        {
            ContextSummary = extraContextParts.Count > 0 ? string.Join("\n\n", extraContextParts) : request.ContextSummary,
            SpatialSummary = spatialSummary
        };

        var effectiveActions = ResolveEffectiveActions(enrichedRequest, adapter);
        var systemPrompt = adapter.BuildSystemPrompt(enrichedRequest, memories, factionPersona);
        var userPrompt = CampaignContextFormatter.BuildUserPrompt(enrichedRequest, memories, effectiveActions);

        Response aiResponse;
        try
        {
            aiResponse = await provider.GenerateAsync(
                new Generation(modelId, userPrompt, request.MaxOutputTokens, systemPrompt),
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            var timeoutResp = new BridgeResponse(
                BridgeProtocol.CurrentVersion,
                request.MessageId,
                request.Game,
                BridgeStatus.Error,
                "TIMEOUT",
                en ? "Provider request timed out." : "La petición al proveedor excedió el tiempo de espera.",
                BridgeProtocol.NoAction,
                "{}",
                null,
                provider.Id,
                modelId,
                null,
                null);
            RecordAuditIfSqlite(request, timeoutResp, provider.Id, modelId);
            return timeoutResp;
        }
        catch (Exception ex)
        {
            return new BridgeResponse(
                BridgeProtocol.CurrentVersion,
                request.MessageId,
                request.Game,
                BridgeStatus.Error,
                "PROVIDER_ERROR",
                SecretRedactor.Redact(ex.Message),
                BridgeProtocol.NoAction,
                "{}",
                null,
                provider.Id,
                modelId,
                null,
                null);
        }

        var parsed = ParseReply(aiResponse.Text);
        var action = adapter.IsActionAllowed(request, parsed.Action) &&
                     effectiveActions.Contains(parsed.Action, StringComparer.OrdinalIgnoreCase)
            ? parsed.Action
            : BridgeProtocol.NoAction;

        var argsJson = action == BridgeProtocol.NoAction ? "{}" : parsed.ArgumentsJson;
        var digest = ProposalIntegrity.Fingerprint(argsJson).Sha256Hex;

        var rawResponse = new BridgeResponse(
            BridgeProtocol.CurrentVersion,
            request.MessageId,
            request.Game,
            BridgeStatus.Ok,
            null,
            parsed.Reply,
            action,
            argsJson,
            digest,
            provider.Id,
            aiResponse.ModelId ?? modelId,
            aiResponse.Usage.InputTokens,
            aiResponse.Usage.OutputTokens);

        var validated = adapter.ValidateAndFormat(request, rawResponse);

        if (validated.Status == BridgeStatus.Ok)
        {
            var shortPlayer = Truncate(request.PlayerMessage, 120);
            var shortReply = Truncate(validated.ReplyText, 120);
            var label = en ? "Reply" : "Respuesta";
            _memory.Record(new FactionMemoryEntry(
                request.CampaignId,
                request.Game,
                request.TargetFaction,
                request.Turn,
                $"{request.PlayerFaction}: \"{shortPlayer}\" -> {label} ({validated.ProposedAction}): \"{shortReply}\"",
                _timeProvider.GetUtcNow()));
            _budget?.Record(request.Game, request.CampaignId, validated.InputTokens, validated.OutputTokens);

            if (activeFeatures.EnableLivingDiplomacy && _memory is SqliteMemoryStore sqliteInbox)
            {
                if (string.Equals(validated.ProposedAction, "declare_war", StringComparison.OrdinalIgnoreCase) && brokenPromises.Length == 0)
                {
                    var activePromises = sqliteInbox.GetPromises(request.Game, request.CampaignId, request.TargetFaction);
                    var actionBroken = DiplomacyNarrativeService.EvaluateBreachesOnWar(
                        activePromises, request.PlayerFaction, request.TargetFaction, request.Turn);
                    foreach (var b in actionBroken)
                    {
                        sqliteInbox.SavePromise(b);
                    }

                    brokenPromises = [.. actionBroken];
                }

                var dispatch = DiplomacyNarrativeService.CreateProactiveDispatch(
                    request, validated.ReplyText, brokenPromises, request.Language, _timeProvider.GetUtcNow());
                sqliteInbox.SaveInboxMessage(dispatch);
            }
        }

        RecordAuditIfSqlite(request, validated, provider.Id, validated.ModelId ?? modelId);
        return validated;
    }

    private void RecordAuditIfSqlite(BridgeRequest request, BridgeResponse response, string? providerId, string? modelId)
    {
        if (_memory is not SqliteMemoryStore sqlite)
        {
            return;
        }

        sqlite.RecordAudit(new AuditEntry(
            $"{request.MessageId}-{Guid.NewGuid():N}",
            _timeProvider.GetUtcNow(),
            request.Game,
            request.CampaignId,
            request.TargetFaction,
            request.Kind.ToString(),
            response.Status.ToString(),
            response.ErrorCode,
            providerId,
            modelId,
            response.InputTokens,
            response.OutputTokens,
            Truncate($"{request.PlayerFaction} -> {request.TargetFaction}: {response.ProposedAction} | {response.ReplyText}", 160)));
    }

    public static StructuredAiReply ParseReply(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return new StructuredAiReply(string.Empty, BridgeProtocol.NoAction, "{}");
        }

        var trimmed = rawText.Trim();
        var candidate = ExtractJsonObject(trimmed);
        if (candidate is not null)
        {
            try
            {
                using var doc = JsonDocument.Parse(candidate);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    var reply = doc.RootElement.TryGetProperty("reply", out var replyProp) && replyProp.ValueKind == JsonValueKind.String
                        ? replyProp.GetString() ?? string.Empty
                        : doc.RootElement.TryGetProperty("respuesta", out var respProp) && respProp.ValueKind == JsonValueKind.String
                            ? respProp.GetString() ?? string.Empty
                            : trimmed;
                    var action = doc.RootElement.TryGetProperty("action", out var actionProp) && actionProp.ValueKind == JsonValueKind.String
                        ? actionProp.GetString()?.Trim() ?? BridgeProtocol.NoAction
                        : BridgeProtocol.NoAction;
                    var args = doc.RootElement.TryGetProperty("arguments", out var argsProp) && argsProp.ValueKind == JsonValueKind.Object
                        ? argsProp.GetRawText()
                        : "{}";
                    return new StructuredAiReply(reply, string.IsNullOrWhiteSpace(action) ? BridgeProtocol.NoAction : action, args);
                }
            }
            catch (JsonException)
            {
                // Fall back to plain text response with safe "none" action.
            }
        }

        return new StructuredAiReply(trimmed, BridgeProtocol.NoAction, "{}");
    }

    private static List<string> ResolveEffectiveActions(BridgeRequest request, IGameAdapter adapter)
    {
        var list = new List<string> { BridgeProtocol.NoAction };
        if (request.AllowedActions is null || request.AllowedActions.Count == 0)
        {
            return list;
        }

        foreach (var act in request.AllowedActions)
        {
            if (string.IsNullOrWhiteSpace(act) || string.Equals(act, BridgeProtocol.NoAction, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (adapter.Capabilities.SupportedActions.Contains(act) && !list.Contains(act, StringComparer.OrdinalIgnoreCase))
            {
                list.Add(act);
            }
        }

        return list;
    }

    private static string? ExtractJsonObject(string text)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return null;
        }

        return text[start..(end + 1)];
    }

    private static bool IsWarDeclarationText(string? contextSummary)
    {
        if (string.IsNullOrWhiteSpace(contextSummary))
        {
            return false;
        }

        return contextSummary.Contains("War declared", StringComparison.OrdinalIgnoreCase) ||
               contextSummary.Contains("Guerra declarada", StringComparison.OrdinalIgnoreCase);
    }

    private static string Truncate(string text, int maxLen)
    {
        var singleLine = text.ReplaceLineEndings(" ").Trim();
        return singleLine.Length <= maxLen ? singleLine : string.Concat(singleLine.AsSpan(0, maxLen), "...");
    }

    private static BridgeResponse Reject(BridgeRequest request, string errorCode, string message) =>
        new(
            BridgeProtocol.CurrentVersion,
            request.MessageId,
            request.Game,
            BridgeStatus.Rejected,
            errorCode,
            message,
            BridgeProtocol.NoAction,
            "{}",
            null,
            null,
            null,
            null,
            null);
}
