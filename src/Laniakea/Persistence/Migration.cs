using System.Text.Json;
using System.Text.Json.Nodes;

namespace Laniakea.Persistence;

/// <summary>
/// <see cref="LaniakeaOptions.OnMigrate"/> for a settings file or a config: a
/// document written by an older <see cref="LaniakeaOptions.SettingsVersion"/>
/// goes through it before anything is read. Shared by both.
/// </summary>
internal static class Migration
{
    public static string? NewerSchema(JsonObject? document, int supported)
    {
        if (!TryReadVersion(document, out var version))
            return $"This file's version ({Shown(document!["version"]!)}) isn't a whole number from 1 to {int.MaxValue}. " +
                $"Version {supported} cannot safely read or update it.";
        if (version > supported)
            return $"This file uses version {version}. Version {supported} cannot safely update it. Use a newer app.";
        return null;
    }

    private static string Shown(JsonNode node)
    {
        var text = node.ToJsonString();
        return text.Length <= 40 ? text : text[..39] + "…";
    }

    /// <summary>
    /// The document's "version": 1 when it has none (files from before versions).
    /// False for anything else that isn't a whole number from 1 up: "99", 99.5,
    /// 2147483648 or 0 could be a newer app's file, so it is neither read nor overwritten.
    /// </summary>
    internal static bool TryReadVersion(JsonObject? document, out int version)
    {
        version = 1;
        if (document?["version"] is not { } node) return true; // absent or null
        if (node is not JsonValue value || node.GetValueKind() != JsonValueKind.Number) return false;
        if (value.TryGetValue<int>(out version)) return version >= 1;
        // A double can round 1.0000000000000001 to 1. Count decimal places
        // in the original JSON token before accepting a decimal or exponent.
        var token = value.ToJsonString().AsSpan();
        var e = token.IndexOfAny('e', 'E');
        var exponent = 0;
        if (e >= 0)
        {
            if (!int.TryParse(token[(e + 1)..], System.Globalization.NumberStyles.AllowLeadingSign,
                    System.Globalization.CultureInfo.InvariantCulture, out exponent)) return false;
            token = token[..e];
        }
        var dot = token.IndexOf('.');
        var fraction = dot < 0 ? 0 : token.Length - dot - 1;
        long digits = 0;
        var zeros = 0;
        foreach (var c in token)
        {
            if (c == '.') continue;
            if (c == '-') return false;
            if (c == '0') { zeros++; continue; }
            if (digits != 0)
            {
                if (zeros > 9) return false;
                for (var i = 0; i < zeros; i++) digits *= 10;
                if (digits > int.MaxValue) return false;
            }
            zeros = 0;
            digits = digits * 10 + (c - '0');
            if (digits > int.MaxValue) return false;
        }
        var power = (long)exponent - fraction + zeros;
        if (digits == 0 || power is < 0 or > 9) return false;
        for (var i = 0; i < power; i++) digits *= 10;
        if (digits > int.MaxValue) return false;
        version = (int)digits;
        return true;
    }

    // Named config files and pasted JSON use the same schema rules. Compact codes do not have a document version.
    internal static string? ReadConfigSettings(JsonObject document, int version, Func<JsonObject, int, JsonObject>? migrate,
        out JsonObject settings)
    {
        settings = [];
        // A custom migration can reshape a whole older document. Require an
        // explicit supported legacy version before handing it a foreign shape;
        // versionless/pasted JSON still needs the normal settings envelope.
        if (NewerSchema(document, version) is { } problem) return problem;
        var reshapingLegacy = migrate is not null && document["version"] is not null &&
            TryReadVersion(document, out var from) && from < version;
        if (document["settings"] is not JsonObject && !reshapingLegacy) return "That isn't a config.";
        if (Upgrade(document, version, migrate)?["settings"] is not JsonObject upgraded) return "That isn't a config.";
        settings = upgraded;
        return null;
    }

    /// <summary>
    /// The document in the current shape. An exception from
    /// <paramref name="migrate"/> comes back as a <see cref="JsonException"/>,
    /// so callers treat it like an unreadable file.
    /// </summary>
    public static JsonObject? Upgrade(JsonObject? document, int version, Func<JsonObject, int, JsonObject>? migrate)
    {
        if (document is null || migrate is null) return document;
        // NewerSchema refused an unreadable version before this; one that still gets here is no version.
        if (!TryReadVersion(document, out var from))
            throw new JsonException("The file's version isn't a whole number from 1 up.");

        if (from >= version) return document;
        try
        {
            return migrate(document, from) ?? throw new InvalidOperationException("Expected a JSON object, got null.");
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            throw new JsonException($"OnMigrate failed going from version {from} to {version}: {error.Message}", error);
        }
    }
}
