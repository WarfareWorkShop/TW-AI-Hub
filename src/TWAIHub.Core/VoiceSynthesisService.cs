using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using TWAIHub.Contracts;

namespace TWAIHub.Core;

public sealed record VoicePlaybackResult(bool Spoke, VoiceProviderKind Provider, string Detail);

// Selectable Level 1 voice engine supporting:
//   - None (silent)
//   - WindowsNative (SAPI / System.Speech via PowerShell — zero GPU cost, zero NuGet deps)
//   - LocalAiModel (local OpenAI-compatible /v1/audio/speech endpoint e.g. LM Studio TTS model)
//   - LocalVoicePack (downloaded voice packs in %LOCALAPPDATA%\TWAIHub\voices\)
// Always enforces Level 3 stealth rule: Enemy AI directives are NEVER spoken aloud.
public sealed class VoiceSynthesisService
{
    private readonly HttpClient? _http;

    public VoiceSynthesisService(HttpClient? httpClient = null)
    {
        _http = httpClient;
    }

    public static bool ShouldSpeak(AiAlignmentRole role, VoiceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.Enabled || settings.Provider == VoiceProviderKind.None)
        {
            return false;
        }

        // Level 3 stealth rule: enemy AI directives stay silent so the human player does not overhear them.
        return role == AiAlignmentRole.Ally;
    }

    public static IReadOnlyList<string> DiscoverLocalVoicePacks(string? voicesDirectory)
    {
        if (string.IsNullOrWhiteSpace(voicesDirectory) || !Directory.Exists(voicesDirectory))
        {
            return [];
        }

        var list = new List<string>();
        foreach (var dir in Directory.GetDirectories(voicesDirectory))
        {
            list.Add(Path.GetFileName(dir));
        }

        foreach (var file in Directory.GetFiles(voicesDirectory))
        {
            var ext = Path.GetExtension(file);
            if (ext.Equals(".onnx", StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".wav", StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".json", StringComparison.OrdinalIgnoreCase))
            {
                list.Add(Path.GetFileName(file));
            }
        }

        return list.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static IReadOnlyList<string> ListWindowsVoices()
    {
        if (!OperatingSystem.IsWindows())
        {
            return [];
        }

        try
        {
            var psi = new ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-Command");
            psi.ArgumentList.Add("Add-Type -AssemblyName System.Speech; (New-Object System.Speech.Synthesis.SpeechSynthesizer).GetInstalledVoices() | ForEach-Object { $_.VoiceInfo.Name }");
            using var proc = Process.Start(psi);
            if (proc is null)
            {
                return [];
            }

            var output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(4000);
            return output
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception)
        {
            return [];
        }
    }

    public async Task<VoicePlaybackResult> SpeakIfAllowedAsync(
        string text,
        AiAlignmentRole role,
        VoiceSettings settings,
        string? localServerBaseUrl = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (string.IsNullOrWhiteSpace(text))
        {
            return new VoicePlaybackResult(false, settings.Provider, "Empty text.");
        }

        if (!ShouldSpeak(role, settings))
        {
            var reason = role == AiAlignmentRole.Enemy
                ? "Silent by design (Enemy AI stealth mode; logged to debug monitor)."
                : "Voice disabled.";
            return new VoicePlaybackResult(false, settings.Provider, reason);
        }

        var cleanText = SanitizeForSpeech(text);
        if (string.IsNullOrWhiteSpace(cleanText))
        {
            return new VoicePlaybackResult(false, settings.Provider, "Empty text after speech sanitization.");
        }

        return settings.Provider switch
        {
            VoiceProviderKind.WindowsNative => await SpeakWindowsNativeAsync(cleanText, settings.VoiceNameOrModel, cancellationToken).ConfigureAwait(false),
            VoiceProviderKind.LocalAiModel => await SpeakLocalAiModelAsync(cleanText, settings.VoiceNameOrModel, localServerBaseUrl, cancellationToken).ConfigureAwait(false),
            VoiceProviderKind.LocalVoicePack => await SpeakLocalVoicePackAsync(cleanText, settings, cancellationToken).ConfigureAwait(false),
            _ => new VoicePlaybackResult(false, VoiceProviderKind.None, "Voice provider set to None.")
        };
    }

    // Strips Markdown, fenced JSON, emojis, and technical punctuation so TTS engines (Windows SAPI / local TTS)
    // only speak natural human prose and never read out "asterisco", "almohadilla", or raw JSON braces.
    public static string SanitizeForSpeech(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var text = raw.Trim();

        // 1. Strip Markdown code fences (```json ... ``` or ``` ... ```).
        text = Regex.Replace(text, @"```[a-zA-Z0-9_-]*\s*", " ", RegexOptions.CultureInvariant);
        text = text.Replace("```", " ", StringComparison.Ordinal);

        // 2. If the payload is (or contains) a JSON object, extract only the natural spoken field.
        var jsonStart = text.IndexOf('{');
        var jsonEnd = text.LastIndexOf('}');
        if (jsonStart >= 0 && jsonEnd > jsonStart)
        {
            var candidate = text[jsonStart..(jsonEnd + 1)];
            try
            {
                using var doc = JsonDocument.Parse(candidate);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    string? extracted = null;
                    foreach (var key in new[] { "reply", "respuesta", "message", "mensaje", "narrative", "summary", "status" })
                    {
                        if (doc.RootElement.TryGetProperty(key, out var prop) && prop.ValueKind == JsonValueKind.String)
                        {
                            var val = prop.GetString();
                            if (!string.IsNullOrWhiteSpace(val))
                            {
                                extracted = val;
                                break;
                            }
                        }
                    }

                    text = extracted ?? text.Remove(jsonStart, jsonEnd - jsonStart + 1);
                }
            }
            catch (JsonException)
            {
                // Not valid JSON; proceed with normal text cleanup.
            }
        }

        // 3. If formatted with labeled Markdown sections (**Respuesta:** ...), keep only the spoken reply.
        var replyLabel = Regex.Match(
            text,
            @"(?:^|\r?\n)\s*(?:\*\*|__)?\s*(?:Respuesta|Reply)\s*:?\s*(?:\*\*|__)?\s*:?\s*(.+)$",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
        if (replyLabel.Success && !string.IsNullOrWhiteSpace(replyLabel.Groups[1].Value))
        {
            text = replyLabel.Groups[1].Value;
        }

        // 4. Convert Markdown links [label](url) -> label and remove bare URLs.
        text = Regex.Replace(text, @"\[([^\]]+)\]\([^)]+\)", "$1");
        text = Regex.Replace(text, @"https?://\S+", " ", RegexOptions.IgnoreCase);

        // 5. Remove Markdown formatting tokens (#, **, *, __, ~~, `, >, list bullets, pipes).
        text = Regex.Replace(text, @"(?m)^\s{0,3}#{1,6}\s*", string.Empty);
        text = Regex.Replace(text, @"(?m)^\s*[-*+•>]\s+", string.Empty);
        text = Regex.Replace(text, @"(?m)^\s*[-=_]{3,}\s*$", " ");
        text = Regex.Replace(text, @"[*_~`#|\\[\]{}<>]", " ");

        // 6. Strip emojis, pictographs, and variation selectors (U+FE0F, surrogate pairs, misc symbols 0x2600..0x27BF).
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsSurrogate(c))
            {
                continue;
            }

            if ((c >= '\u2600' && c <= '\u27BF') || c == '\uFE0F' || c == '\u200D')
            {
                sb.Append(' ');
                continue;
            }

            // Replace em/en dashes with a natural pause.
            if (c == '\u2014' || c == '\u2013')
            {
                sb.Append(", ");
                continue;
            }

            sb.Append(c);
        }

        // 7. Collapse whitespace and trim stray punctuation.
        var cleaned = Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        cleaned = Regex.Replace(cleaned, @"\s+([,.;:!?])", "$1");
        return cleaned;
    }

    private static string TruncateAtSentence(string text, int maxChars)
    {
        if (text.Length <= maxChars)
        {
            return text;
        }

        var slice = text[..maxChars];
        var lastEnd = slice.LastIndexOfAny(['.', '!', '?']);
        return lastEnd >= maxChars / 2 ? slice[..(lastEnd + 1)].Trim() : slice.Trim();
    }

    private static async Task<VoicePlaybackResult> SpeakWindowsNativeAsync(
        string text,
        string? voiceName,
        CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new VoicePlaybackResult(false, VoiceProviderKind.WindowsNative, "Windows SAPI only available on Windows.");
        }

        var safeText = TruncateAtSentence(text, 360);
        var b64Text = Convert.ToBase64String(Encoding.UTF8.GetBytes(safeText));
        var b64Voice = string.IsNullOrWhiteSpace(voiceName)
            ? string.Empty
            : Convert.ToBase64String(Encoding.UTF8.GetBytes(voiceName));

        var script =
            "Add-Type -AssemblyName System.Speech; " +
            "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer; " +
            $"$v = [System.Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('{b64Voice}')); " +
            "if ($v) { try { $s.SelectVoice($v) } catch {} }; " +
            $"$t = [System.Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('{b64Text}')); " +
            "$s.Speak($t);";

        var psi = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-Command");
        psi.ArgumentList.Add(script);

        using var proc = Process.Start(psi);
        if (proc is null)
        {
            return new VoicePlaybackResult(false, VoiceProviderKind.WindowsNative, "Failed to launch speech host.");
        }

        await proc.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        return new VoicePlaybackResult(proc.ExitCode == 0, VoiceProviderKind.WindowsNative, $"Windows SAPI ({voiceName ?? "default"})");
    }

    private async Task<VoicePlaybackResult> SpeakLocalAiModelAsync(
        string text,
        string? modelId,
        string? localBaseUrl,
        CancellationToken cancellationToken)
    {
        if (_http is null || string.IsNullOrWhiteSpace(localBaseUrl) || string.IsNullOrWhiteSpace(modelId))
        {
            return new VoicePlaybackResult(false, VoiceProviderKind.LocalAiModel, "Local voice model or server URL not configured.");
        }

        var endpoint = $"{localBaseUrl.TrimEnd('/')}/audio/speech";
        try
        {
            using var resp = await _http.PostAsJsonAsync(
                endpoint,
                new { model = modelId, input = text, voice = "alloy", response_format = "wav" },
                cancellationToken).ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                return new VoicePlaybackResult(false, VoiceProviderKind.LocalAiModel, $"Local speech endpoint HTTP {(int)resp.StatusCode} ({modelId}).");
            }

            var bytes = await resp.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            if (bytes.Length == 0)
            {
                return new VoicePlaybackResult(false, VoiceProviderKind.LocalAiModel, "Empty audio payload.");
            }

            var tmpWav = Path.Combine(Path.GetTempPath(), $"twaihub-tts-{Guid.NewGuid():N}.wav");
            await File.WriteAllBytesAsync(tmpWav, bytes, cancellationToken).ConfigureAwait(false);
            PlayWavFile(tmpWav);
            return new VoicePlaybackResult(true, VoiceProviderKind.LocalAiModel, $"Local AI voice ({modelId})");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return new VoicePlaybackResult(false, VoiceProviderKind.LocalAiModel, $"Local AI voice unavailable: {ex.Message}");
        }
    }

    private static async Task<VoicePlaybackResult> SpeakLocalVoicePackAsync(
        string text,
        VoiceSettings settings,
        CancellationToken cancellationToken)
    {
        var packs = DiscoverLocalVoicePacks(settings.LocalVoicesDirectory);
        if (packs.Count == 0)
        {
            return new VoicePlaybackResult(false, VoiceProviderKind.LocalVoicePack, $"No voice packs found in {settings.LocalVoicesDirectory ?? "(unset)"}.");
        }

        var chosen = !string.IsNullOrWhiteSpace(settings.VoiceNameOrModel) && packs.Contains(settings.VoiceNameOrModel, StringComparer.OrdinalIgnoreCase)
            ? settings.VoiceNameOrModel
            : packs[0];

        var fullPath = Path.Combine(settings.LocalVoicesDirectory!, chosen);
        if (File.Exists(fullPath) && fullPath.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
        {
            PlayWavFile(fullPath);
            return new VoicePlaybackResult(true, VoiceProviderKind.LocalVoicePack, $"Played local voice clip: {chosen}");
        }

        // Fall back to Windows native voice if the downloaded pack is a metadata/model folder without bundled piper.exe.
        var fallback = await SpeakWindowsNativeAsync(text, null, cancellationToken).ConfigureAwait(false);
        return new VoicePlaybackResult(fallback.Spoke, VoiceProviderKind.LocalVoicePack, $"Voice pack '{chosen}' ready (fallback SAPI).");
    }

    private static void PlayWavFile(string wavPath)
    {
        if (!OperatingSystem.IsWindows() || !File.Exists(wavPath))
        {
            return;
        }

        var safePath = wavPath.Replace("'", "''", StringComparison.Ordinal);
        var psi = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-Command");
        psi.ArgumentList.Add($"(New-Object Media.SoundPlayer '{safePath}').PlaySync()");
        _ = Process.Start(psi);
    }
}
