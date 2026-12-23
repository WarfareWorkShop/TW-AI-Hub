using TWAIHub.Contracts;

namespace TWAIHub.Adapters;

// Idempotent JSONL command writer targeting rfuzzo/TWASE (MIT License) workflows for Total War: Attila.
// Writes TwaseActionEnvelope lines without bundling any third-party DLL binaries.
public sealed class AttilaTwaseCommandWriter
{
    public const string CommandsFileName = "twai_attila_twase_commands.jsonl";
    public const string ProcessedFileName = "twai_attila_twase_processed.txt";
    public const string AcksFileName = "twai_attila_twase_acks.log";

    public AttilaTwaseCommandWriter(string attilaGameDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(attilaGameDirectory);
        GameDirectory = Path.GetFullPath(attilaGameDirectory);
        CommandsPath = Path.Combine(GameDirectory, CommandsFileName);
        ProcessedPath = Path.Combine(GameDirectory, ProcessedFileName);
        AcksPath = Path.Combine(GameDirectory, AcksFileName);
    }

    public string GameDirectory { get; }
    public string CommandsPath { get; }
    public string ProcessedPath { get; }
    public string AcksPath { get; }

    public TwaseDetectionResult InspectInstallation() =>
        TwaseBridgeContract.Detect(GameDirectory);

    public async Task<bool> AppendEnvelopeAsync(
        BridgeRequest request,
        BridgeResponse response,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(response);
        if (response.Status != BridgeStatus.Ok)
        {
            return false;
        }

        Directory.CreateDirectory(GameDirectory);
        var processed = LoadProcessedIds();
        if (processed.Contains(request.MessageId))
        {
            return false;
        }

        var envelope = TwaseBridgeContract.FromBridgeResponse(request, response);
        var jsonLine = TwaseBridgeContract.SerializeEnvelope(envelope);
        await File.AppendAllTextAsync(CommandsPath, jsonLine + "\n", cancellationToken).ConfigureAwait(false);
        await File.AppendAllTextAsync(ProcessedPath, request.MessageId + "\n", cancellationToken).ConfigureAwait(false);
        return true;
    }

    public IReadOnlyList<(string MessageId, string Status, string Detail)> ReadAcks()
    {
        if (!File.Exists(AcksPath))
        {
            return [];
        }

        var list = new List<(string, string, string)>();
        foreach (var line in File.ReadLines(AcksPath))
        {
            if (!line.StartsWith("ACK|", StringComparison.Ordinal))
            {
                continue;
            }

            var parts = line.Split('|', 4);
            if (parts.Length >= 4)
            {
                list.Add((parts[1], parts[2], parts[3]));
            }
        }

        return list;
    }

    private HashSet<string> LoadProcessedIds()
    {
        if (!File.Exists(ProcessedPath))
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        return File.ReadLines(ProcessedPath)
            .Select(l => l.Trim())
            .Where(l => l.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
    }
}
