using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Laniakea.Configs;

/// <summary>
/// Settings as one short line to paste anywhere:
/// <c>CFG1-&lt;app id&gt;-&lt;data&gt;-&lt;checksum&gt;</c> (<c>THM1</c> for a theme).
/// The data is the settings' JSON, Brotli-compressed, in URL-safe Base64. The
/// app id is a hash of the app's id or title, so a code from another app is
/// refused; the checksum (CRC32 of the data) catches a code that was cut off
/// or mistyped.
/// </summary>
internal static class ShareCode
{
    public const string ConfigPrefix = "CFG1";
    public const string ThemePrefix = "THM1";

    /// <summary>Longer codes are refused before anything is decoded.</summary>
    public const int MaxCodeLength = 64 * 1024;

    // A code can't unpack into more than this (a small code that unpacks into gigabytes is refused).
    private const int MaxJsonBytes = 1024 * 1024;

    /// <summary>Six hex digits from the app's title, the same on every machine.</summary>
    public static string AppId(string title) => Crc32.Of(Encoding.UTF8.GetBytes(title.Trim().ToUpperInvariant())).ToString("x8")[..6];

    public static string Encode(string prefix, string title, JsonObject settings) =>
        EncodeFor(prefix, AppId(title), settings);

    /// <summary>Encodes for an already computed app id (the identity's, or <see cref="AppId"/>).</summary>
    public static string EncodeFor(string prefix, string appId, JsonObject settings)
    {
        var json = Encoding.UTF8.GetBytes(settings.ToJsonString());
        if (json.Length > MaxJsonBytes) throw new InvalidOperationException("The export exceeds 1 MB of JSON.");
        using var packed = new MemoryStream();
        using (var brotli = new BrotliStream(packed, CompressionLevel.SmallestSize, leaveOpen: true))
            brotli.Write(json);
        var data = Convert.ToBase64String(packed.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var code = $"{prefix}-{appId}-{data}-{Crc32.Of(Encoding.ASCII.GetBytes(data)):x8}";
        if (code.Length > MaxCodeLength) throw new InvalidOperationException("The export exceeds 64 KB of text.");
        return code;
    }

    /// <summary>
    /// Reads a code made by <see cref="Encode"/> for this app. Returns null and
    /// the settings, or a message saying what is wrong. Never throws.
    /// </summary>
    public static string? Decode(string prefix, string title, string? text, out JsonObject settings) =>
        DecodeAny([(prefix, AppId(title))], prefix == ThemePrefix, text, out settings);

    /// <summary>
    /// Reads a code that may use the current or the older prefix and app id.
    /// One accepted pair is enough. Never throws.
    /// </summary>
    public static string? DecodeAny(IReadOnlyList<(string Prefix, string AppId)> accepted, bool theme,
        string? text, out JsonObject settings)
    {
        settings = [];
        text = text?.Trim() ?? "";
        if (text.Length == 0) return "The clipboard is empty.";
        if (text.Length > MaxCodeLength) return "That code is too long (over 64 KB).";

        // The data's Base64 can hold '-' too: the prefix and app id come first, the checksum last.
        var parts = text.Split('-', 3);
        var last = parts.Length == 3 ? parts[2].LastIndexOf('-') : -1;
        if (last < 0) return NotACode(theme);
        var knownPrefix = accepted.Any(pair => parts[0].Equals(pair.Prefix, StringComparison.OrdinalIgnoreCase));
        if (!knownPrefix) return NotACode(theme);
        if (!accepted.Any(pair => parts[0].Equals(pair.Prefix, StringComparison.OrdinalIgnoreCase)
            && parts[1].Equals(pair.AppId, StringComparison.OrdinalIgnoreCase)))
            return "That code is for a different app.";
        var data = parts[2][..last];
        if (!uint.TryParse(parts[2][(last + 1)..], System.Globalization.NumberStyles.HexNumber, null, out var checksum)
            || Crc32.Of(Encoding.ASCII.GetBytes(data)) != checksum)
            return "That code is damaged or cut off. Copy all of it again.";

        try
        {
            var base64 = data.Replace('-', '+').Replace('_', '/');
            var packed = Convert.FromBase64String(base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '='));
            using var brotli = new BrotliStream(new MemoryStream(packed), CompressionMode.Decompress);
            using var json = new MemoryStream();
            var buffer = new byte[16 * 1024];
            int read;
            while ((read = brotli.Read(buffer)) > 0)
            {
                if (json.Length + read > MaxJsonBytes) return "That code is too big.";
                json.Write(buffer, 0, read);
            }

            if (JsonNode.Parse(json.ToArray(), documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false }) is not JsonObject parsed) return "That code is damaged.";
            settings = parsed;
            return null;
        }
        catch (Exception error) when (error is FormatException or InvalidDataException or JsonException or IOException)
        {
            return "That code is damaged.";
        }
    }

    private static string NotACode(bool theme) => theme ? "That isn't a theme code." : "That isn't a config code.";
}

/// <summary>CRC-32 (the zip/PNG one).</summary>
internal static class Crc32
{
    private static readonly uint[] Table = MakeTable();

    public static uint Of(ReadOnlySpan<byte> bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
            crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return ~crc;
    }

    private static uint[] MakeTable()
    {
        var table = new uint[256];
        for (var i = 0u; i < 256; i++)
        {
            var c = i;
            for (var k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[i] = c;
        }

        return table;
    }
}
