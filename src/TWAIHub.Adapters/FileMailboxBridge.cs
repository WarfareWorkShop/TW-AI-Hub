using System.Text;
using System.Text.Json;
using TWAIHub.Contracts;

namespace TWAIHub.Adapters;

// Safe local JSON mailbox bridge (inbox/*.request.json -> processed/ or failed/, outbox/<id>.response.json).
public sealed class FileMailboxBridge
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public FileMailboxBridge(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        RootDirectory = Path.GetFullPath(rootDirectory);
        InboxDirectory = Path.Combine(RootDirectory, "inbox");
        OutboxDirectory = Path.Combine(RootDirectory, "outbox");
        ProcessedDirectory = Path.Combine(RootDirectory, "processed");
        FailedDirectory = Path.Combine(RootDirectory, "failed");
    }

    public string RootDirectory { get; }
    public string InboxDirectory { get; }
    public string OutboxDirectory { get; }
    public string ProcessedDirectory { get; }
    public string FailedDirectory { get; }

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(InboxDirectory);
        Directory.CreateDirectory(OutboxDirectory);
        Directory.CreateDirectory(ProcessedDirectory);
        Directory.CreateDirectory(FailedDirectory);
    }

    public async Task EnqueueRequestAsync(BridgeRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureSafeId(request.MessageId);
        EnsureDirectories();

        var json = JsonSerializer.Serialize(request, JsonOptions);
        var bytes = Utf8NoBom.GetBytes(json);
        if (bytes.Length > BridgeProtocol.MaxMessageBytes)
        {
            throw new InvalidDataException($"Mensaje excede {BridgeProtocol.MaxMessageBytes} bytes.");
        }

        var target = Path.Combine(InboxDirectory, $"{request.MessageId}.request.json");
        var tmp = $"{target}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllBytesAsync(tmp, bytes, cancellationToken).ConfigureAwait(false);
        File.Move(tmp, target, overwrite: true);
    }

    public async Task<int> ProcessPendingAsync(
        Func<BridgeRequest, CancellationToken, Task<BridgeResponse>> handler,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handler);
        EnsureDirectories();

        var files = Directory.GetFiles(InboxDirectory, "*.request.json")
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var processedCount = 0;
        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var info = new FileInfo(file);
            if (!info.Exists)
            {
                continue;
            }

            if (info.Length > BridgeProtocol.MaxMessageBytes)
            {
                MoveSafe(file, FailedDirectory);
                continue;
            }

            BridgeRequest? request;
            try
            {
                var bytes = await File.ReadAllBytesAsync(file, cancellationToken).ConfigureAwait(false);
                request = JsonSerializer.Deserialize<BridgeRequest>(bytes, JsonOptions);
                if (request is null || string.IsNullOrWhiteSpace(request.MessageId))
                {
                    MoveSafe(file, FailedDirectory);
                    continue;
                }

                EnsureSafeId(request.MessageId);
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException or ArgumentException)
            {
                MoveSafe(file, FailedDirectory);
                continue;
            }

            var response = await handler(request, cancellationToken).ConfigureAwait(false);
            await WriteResponseAtomicAsync(request.MessageId, response, cancellationToken).ConfigureAwait(false);
            MoveSafe(file, ProcessedDirectory);
            processedCount++;
        }

        return processedCount;
    }

    public async Task<BridgeResponse?> ReadResponseAsync(string messageId, CancellationToken cancellationToken = default)
    {
        EnsureSafeId(messageId);
        var path = Path.Combine(OutboxDirectory, $"{messageId}.response.json");
        if (!File.Exists(path))
        {
            return null;
        }

        var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize<BridgeResponse>(bytes, JsonOptions);
    }

    private async Task WriteResponseAtomicAsync(
        string messageId,
        BridgeResponse response,
        CancellationToken cancellationToken)
    {
        EnsureSafeId(messageId);
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var bytes = Utf8NoBom.GetBytes(json);
        var target = Path.Combine(OutboxDirectory, $"{messageId}.response.json");
        var tmp = $"{target}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllBytesAsync(tmp, bytes, cancellationToken).ConfigureAwait(false);
        File.Move(tmp, target, overwrite: true);
    }

    private static void MoveSafe(string sourceFile, string destinationDirectory)
    {
        var name = Path.GetFileName(sourceFile);
        var destination = Path.Combine(destinationDirectory, name);
        if (File.Exists(destination))
        {
            destination = Path.Combine(destinationDirectory, $"{Guid.NewGuid():N}-{name}");
        }

        File.Move(sourceFile, destination);
    }

    public static void EnsureSafeId(string messageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        if (messageId.Contains("..", StringComparison.Ordinal) ||
            messageId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            Path.IsPathRooted(messageId))
        {
            throw new ArgumentException($"Identificador de mensaje no seguro: {messageId}", nameof(messageId));
        }
    }
}
