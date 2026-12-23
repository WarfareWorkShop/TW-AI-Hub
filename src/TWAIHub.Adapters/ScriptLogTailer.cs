using System.Text;
using System.Text.Json;
using TWAIHub.Contracts;

namespace TWAIHub.Adapters;

public sealed record ScriptLogMarker(GameId Game, string Tag, string RawJson, BridgeRequest Request);

// Incremental tailer for Total War script_log_*.txt files.
// Handles partial lines, log truncation/rotation, and malformed payloads safely.
public sealed class ScriptLogTailer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly (string Tag, GameId Game)[] KnownTags =
    [
        ("[TWAI_WH3]", GameId.Warhammer3),
        ("[TWAI_ROME2]", GameId.Rome2),
        ("[TWAI_SHOGUN2]", GameId.Shogun2),
        ("[TWAI_ATTILA]", GameId.Attila),
        ("[TWAI_3K]", GameId.ThreeKingdoms),
        ("[TWAI_PHARAOH]", GameId.TroyPharaoh)
    ];

    private long _offset;
    private string _partialLine = string.Empty;

    public ScriptLogTailer(string logFilePath, bool startAtEnd = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logFilePath);
        LogFilePath = Path.GetFullPath(logFilePath);
        if (startAtEnd && File.Exists(LogFilePath))
        {
            _offset = new FileInfo(LogFilePath).Length;
        }
    }

    public string LogFilePath { get; }
    public long CurrentOffset => _offset;
    public int InvalidLineCount { get; private set; }

    public IReadOnlyList<ScriptLogMarker> ReadNewMarkers(ContentLanguage defaultLanguage = ContentLanguage.Es)
    {
        if (!File.Exists(LogFilePath))
        {
            return [];
        }

        using var stream = new FileStream(LogFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length < _offset)
        {
            // Log rotated or truncated by a new game launch.
            _offset = 0;
            _partialLine = string.Empty;
        }

        if (stream.Length == _offset)
        {
            return [];
        }

        stream.Seek(_offset, SeekOrigin.Begin);
        var toRead = checked((int)Math.Min(stream.Length - _offset, 1024 * 1024));
        var buffer = new byte[toRead];
        var read = stream.Read(buffer, 0, toRead);
        _offset += read;

        var chunk = _partialLine + Encoding.UTF8.GetString(buffer, 0, read);
        var lines = chunk.Split('\n');
        var hasTrailingNewline = chunk.EndsWith('\n');

        var completeCount = hasTrailingNewline ? lines.Length : lines.Length - 1;
        _partialLine = hasTrailingNewline ? string.Empty : lines[^1];

        var results = new List<ScriptLogMarker>();
        for (var i = 0; i < completeCount; i++)
        {
            var line = lines[i].TrimEnd('\r');
            if (TryParseLine(line, defaultLanguage, out var marker) && marker is not null)
            {
                results.Add(marker);
            }
        }

        return results;
    }

    public bool TryParseLine(string line, ContentLanguage defaultLanguage, out ScriptLogMarker? marker)
    {
        marker = null;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        foreach (var (tag, game) in KnownTags)
        {
            var idx = line.IndexOf(tag, StringComparison.Ordinal);
            if (idx < 0)
            {
                continue;
            }

            var payload = line[(idx + tag.Length)..].Trim();
            if (!payload.StartsWith('{'))
            {
                // Status lines such as MULTIPLAYER_DISABLED are not JSON requests.
                return false;
            }

            if (Encoding.UTF8.GetByteCount(payload) > BridgeProtocol.MaxMessageBytes)
            {
                InvalidLineCount++;
                return false;
            }

            try
            {
                using var doc = JsonDocument.Parse(payload);
                var root = doc.RootElement;
                var version = root.TryGetProperty("protocolVersion", out var vProp) && vProp.ValueKind == JsonValueKind.String
                    ? vProp.GetString() ?? BridgeProtocol.CurrentVersion
                    : BridgeProtocol.CurrentVersion;
                var messageId = root.TryGetProperty("messageId", out var idProp) && idProp.ValueKind == JsonValueKind.String
                    ? idProp.GetString() ?? $"log-{Guid.NewGuid():N}"
                    : $"log-{Guid.NewGuid():N}";
                var campaignId = root.TryGetProperty("campaignId", out var cProp) && cProp.ValueKind == JsonValueKind.String
                    ? cProp.GetString() ?? "default"
                    : "default";
                var turn = root.TryGetProperty("turn", out var tProp) && tProp.TryGetInt32(out var tVal) ? tVal : 1;
                var isMp = root.TryGetProperty("isMultiplayer", out var mpProp) && mpProp.ValueKind == JsonValueKind.True;
                var kind = root.TryGetProperty("kind", out var kProp) && kProp.ValueKind == JsonValueKind.String &&
                           Enum.TryParse<BridgeRequestKind>(kProp.GetString(), ignoreCase: true, out var parsedKind)
                    ? parsedKind
                    : BridgeRequestKind.CampaignBriefing;
                var playerFaction = root.TryGetProperty("playerFaction", out var pfProp) && pfProp.ValueKind == JsonValueKind.String
                    ? pfProp.GetString() ?? "player"
                    : "player";
                var targetFaction = root.TryGetProperty("targetFaction", out var tfProp) && tfProp.ValueKind == JsonValueKind.String
                    ? tfProp.GetString() ?? playerFaction
                    : playerFaction;
                var playerMessage = root.TryGetProperty("playerMessage", out var pmProp) && pmProp.ValueKind == JsonValueKind.String
                    ? pmProp.GetString() ?? "Solicitud de informe de turno."
                    : (defaultLanguage == ContentLanguage.En ? "Turn briefing request." : "Solicitud de informe de turno.");
                var context = root.TryGetProperty("contextSummary", out var csProp) && csProp.ValueKind == JsonValueKind.String
                    ? csProp.GetString()
                    : null;
                var spatial = root.TryGetProperty("spatialSummary", out var ssProp) && ssProp.ValueKind == JsonValueKind.String
                    ? ssProp.GetString()
                    : null;
                var lang = root.TryGetProperty("language", out var lProp) && lProp.ValueKind == JsonValueKind.String
                    ? LanguageHelper.ParseOrDefault(lProp.GetString(), defaultLanguage)
                    : defaultLanguage;

                List<string>? allowed = null;
                if (root.TryGetProperty("allowedActions", out var aaProp) && aaProp.ValueKind == JsonValueKind.Array)
                {
                    allowed = aaProp.EnumerateArray()
                        .Where(e => e.ValueKind == JsonValueKind.String)
                        .Select(e => e.GetString()!)
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .ToList();
                }

                var req = new BridgeRequest(
                    version,
                    messageId,
                    game,
                    campaignId,
                    turn,
                    isMp,
                    kind,
                    playerFaction,
                    targetFaction,
                    playerMessage,
                    context,
                    spatial,
                    allowed,
                    400,
                    lang);

                marker = new ScriptLogMarker(game, tag, payload, req);
                return true;
            }
            catch (JsonException)
            {
                InvalidLineCount++;
                return false;
            }
        }

        return false;
    }

    public static string SerializeMarker(ScriptLogMarker marker) =>
        $"{marker.Tag} {JsonSerializer.Serialize(marker.Request, JsonOptions)}";
}
