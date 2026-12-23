using System.Text.Json;
using TWAIHub.Contracts;

namespace TWAIHub.Adapters;

// Integration contract & detection helper for rfuzzo/TWASE (Total War: Attila Script Extender, MIT License).
// No external TWASE DLL binaries are bundled; this module detects user-installed TWASE and produces
// compatible JSON command envelopes matching JosipTheorem/total-war-attila-llm-ai (MIT License) workflows.
public sealed record TwaseDetectionResult(
    bool AttilaFound,
    bool TwaseInstalled,
    string? AttilaPath,
    string? TwaseArtifactPath,
    string Notes);

public sealed record TwaseActionEnvelope(
    string ProtocolVersion,
    string MessageId,
    string CampaignId,
    int Turn,
    string FactionKey,
    string ActionType,
    string TargetKey,
    string ArgumentsJson);

public static class TwaseBridgeContract
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private static readonly string[] TwaseIndicators =
    [
        "twase.dll",
        "TWASE.dll",
        "twase_loader.exe",
        "state_writer.dll",
        "d3d9.dll"
    ];

    public static TwaseDetectionResult Detect(string? attilaInstallPath)
    {
        if (string.IsNullOrWhiteSpace(attilaInstallPath) || !Directory.Exists(attilaInstallPath))
        {
            return new TwaseDetectionResult(
                AttilaFound: false,
                TwaseInstalled: false,
                AttilaPath: null,
                TwaseArtifactPath: null,
                Notes: "Total War: Attila path not provided or not found.");
        }

        var full = Path.GetFullPath(attilaInstallPath);
        var exeExists = File.Exists(Path.Combine(full, "Attila.exe"));
        foreach (var indicator in TwaseIndicators)
        {
            var candidate = Path.Combine(full, indicator);
            if (File.Exists(candidate))
            {
                return new TwaseDetectionResult(
                    AttilaFound: exeExists,
                    TwaseInstalled: true,
                    AttilaPath: full,
                    TwaseArtifactPath: candidate,
                    Notes: $"Detected TWASE/bridge component '{indicator}' (MIT integration target).");
            }
        }

        return new TwaseDetectionResult(
            AttilaFound: exeExists,
            TwaseInstalled: false,
            AttilaPath: full,
            TwaseArtifactPath: null,
            Notes: "Attila directory found, but rfuzzo/TWASE (MIT) is not installed yet.");
    }

    public static string SerializeEnvelope(TwaseActionEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        return JsonSerializer.Serialize(envelope, JsonOptions);
    }

    public static TwaseActionEnvelope FromBridgeResponse(BridgeRequest request, BridgeResponse response)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(response);
        return new TwaseActionEnvelope(
            BridgeProtocol.CurrentVersion,
            request.MessageId,
            request.CampaignId,
            request.Turn,
            request.PlayerFaction,
            response.ProposedAction,
            request.TargetFaction,
            response.ProposedActionArgumentsJson);
    }
}
