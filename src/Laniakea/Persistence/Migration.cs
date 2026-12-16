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
        if (document?["version"] is JsonValue value && value.TryGetValue<int>(out var version) && version > supported)
            return $"This file uses version {version}. Version {supported} cannot safely update it. Use a newer app.";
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
        var from = 1;
        try
        {
            from = document["version"]?.GetValue<int>() ?? 1;
        }
        catch (Exception error) when (error is InvalidOperationException or FormatException)
        {
            // A hand-edited version that isn't a number: treat it as the first.
        }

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
