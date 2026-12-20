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
        // 2.0 is a whole number too; 99.5 and 2147483648 aren't one this app can hold.
        if (value.TryGetValue<double>(out var number) && number == Math.Floor(number) && number is >= 1 and <= int.MaxValue)
        {
            version = (int)number;
            return true;
        }
        return false;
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
            return migrate(document, from);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            throw new JsonException($"OnMigrate failed going from version {from} to {version}: {error.Message}", error);
        }
    }
}
