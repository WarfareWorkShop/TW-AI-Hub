using System.Globalization;
using System.Text;
using System.Text.Json;
using TWAIHub.Contracts;

namespace TWAIHub.Adapters;

public sealed record Rome2AckEntry(string MessageId, string Status, string Detail);

// Safe structured command writer for Rome II's bidirectional bridge (NO Lua code execution).
// Protocol: ACTION|<msgId>|<action>|<factionA>|<factionB>|<amount>|<replyPreview>
public sealed class Rome2CommandWriter
{
    public const string EventsFileName = "twai_rome2_events.log";
    public const string CommandsFileName = "twai_rome2_commands.jsonl";
    public const string AcksFileName = "twai_rome2_acks.log";
    public const string StateFileName = "twai_rome2_state.json";
    public const int MaxGiftAmount = 50_000;

    private static readonly HashSet<string> ExecutableActions = new(StringComparer.OrdinalIgnoreCase)
    {
        BridgeProtocol.NoAction,
        "ping",
        "snapshot",
        "notify",
        "propose_trade",
        "propose_peace",
        "propose_alliance",
        "declare_war",
        "send_gift"
    };

    private static readonly UTF8Encoding Utf8NoBom = new(false);

    public Rome2CommandWriter(string gameRootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameRootDirectory);
        GameRootDirectory = Path.GetFullPath(gameRootDirectory);
        EventsPath = Path.Combine(GameRootDirectory, EventsFileName);
        CommandsPath = Path.Combine(GameRootDirectory, CommandsFileName);
        AcksPath = Path.Combine(GameRootDirectory, AcksFileName);
        StatePath = Path.Combine(GameRootDirectory, StateFileName);
    }

    public string GameRootDirectory { get; }
    public string EventsPath { get; }
    public string CommandsPath { get; }
    public string AcksPath { get; }
    public string StatePath { get; }

    public async Task AppendResponseCommandAsync(
        BridgeRequest request,
        BridgeResponse response,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(response);

        var action = ExecutableActions.Contains(response.ProposedAction)
            ? response.ProposedAction
            : BridgeProtocol.NoAction;

        var amount = 0;
        if (string.Equals(action, "send_gift", StringComparison.OrdinalIgnoreCase))
        {
            amount = ExtractSafeGiftAmount(response.ProposedActionArgumentsJson);
            if (amount <= 0)
            {
                action = BridgeProtocol.NoAction;
            }
        }

        var line = FormatCommandLine(
            request.MessageId,
            action,
            request.PlayerFaction,
            request.TargetFaction,
            amount,
            response.ReplyText);

        await File.AppendAllTextAsync(CommandsPath, line + "\n", Utf8NoBom, cancellationToken).ConfigureAwait(false);
    }

    public IReadOnlyList<Rome2AckEntry> ReadAcks()
    {
        if (!File.Exists(AcksPath))
        {
            return [];
        }

        var list = new List<Rome2AckEntry>();
        foreach (var raw in File.ReadAllLines(AcksPath, Utf8NoBom))
        {
            var parts = raw.Split('|', 4);
            if (parts.Length == 4 && string.Equals(parts[0], "ACK", StringComparison.Ordinal))
            {
                list.Add(new Rome2AckEntry(parts[1], parts[2], parts[3]));
            }
        }

        return list;
    }

    public static string FormatCommandLine(
        string messageId,
        string action,
        string factionA,
        string factionB,
        int amount,
        string replyText)
    {
        var safePreview = SanitizeField(replyText, 240);
        return string.Format(
            CultureInfo.InvariantCulture,
            "ACTION|{0}|{1}|{2}|{3}|{4}|{5}",
            SanitizeField(messageId, 80),
            SanitizeField(action, 40),
            SanitizeField(factionA, 80),
            SanitizeField(factionB, 80),
            Math.Clamp(amount, 0, MaxGiftAmount),
            safePreview);
    }

    public static int ExtractSafeGiftAmount(string? argsJson)
    {
        if (string.IsNullOrWhiteSpace(argsJson))
        {
            return 0;
        }

        try
        {
            using var doc = JsonDocument.Parse(argsJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("amount", out var prop) &&
                prop.TryGetInt32(out var val))
            {
                return Math.Clamp(val, 0, MaxGiftAmount);
            }
        }
        catch (JsonException)
        {
            // Safe fallback.
        }

        return 0;
    }

    private static string SanitizeField(string? value, int maxLen)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var cleaned = value
            .Replace('|', '/')
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Trim();

        return cleaned.Length <= maxLen ? cleaned : cleaned[..maxLen];
    }
}
