using System.Text.Json;
using System.Text.Json.Nodes;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Configs;

/// <summary>A saved config: its name and when it was last saved.</summary>
internal sealed record ConfigEntry(string Name, DateTime Saved);

/// <summary>
/// Named configs: one JSON file per config in a folder next to the exe, in the
/// same format as the settings file (so a settings file dropped in the folder
/// is a config too). Only the developer's settings are in a config, not the theme.
/// </summary>
internal sealed class ConfigStore(Func<IEnumerable<Row>> rows, string folder, ChangeTracker? changes = null)
{
    public const int MaxNameLength = 32;
    private const long RefreshMilliseconds = 2000;

    /// <summary>The developer's <see cref="LaniakeaOptions.SettingsVersion"/>, written as "version".</summary>
    public int Version { get; init; } = 1;

    /// <summary><see cref="LaniakeaOptions.OnMigrate"/>: turns an older config into the current shape.</summary>
    public Func<JsonObject, int, JsonObject>? Migrate { get; init; }

    private IReadOnlyList<ConfigEntry> _entries = [];
    private long _listedAt;
    private bool _stale = true;

    public string Folder { get; } = folder;

    /// <summary>The configs, newest first. Re-read from disk every two seconds.</summary>
    public IReadOnlyList<ConfigEntry> List()
    {
        var now = Environment.TickCount64;
        if (!_stale && now - _listedAt < RefreshMilliseconds) return _entries;
        _listedAt = now;
        _stale = false;
        try
        {
            _entries = Directory.Exists(Folder)
                ? Directory.EnumerateFiles(Folder, "*.json")
                    .Select(file => new ConfigEntry(Path.GetFileNameWithoutExtension(file), File.GetLastWriteTime(file)))
                    .OrderByDescending(entry => entry.Saved)
                    .ToList()
                : [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _entries = [];
        }
        return _entries;
    }

    /// <summary>
    /// A name safe for a file: letters, digits, spaces, - and _, at most 32 characters. Empty if nothing is left.
    /// A name Windows keeps for a device (CON, NUL, COM1, LPT1...) gets a trailing _, so it saves like any other.
    /// </summary>
    public static string Clean(string? name)
    {
        var kept = new string((name ?? "").Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_').ToArray()).Trim();
        if (kept.Length > MaxNameLength) kept = kept[..MaxNameLength].TrimEnd();
        return IsDeviceName(kept) ? kept + "_" : kept;
    }

    // Windows also refuses "con " (trailing spaces are trimmed above) and "con.json" (the extension is ours).
    private static bool IsDeviceName(string name) => name.ToUpperInvariant() switch
    {
        "CON" or "PRN" or "AUX" or "NUL" => true,
        ['C', 'O', 'M', >= '1' and <= '9'] or ['L', 'P', 'T', >= '1' and <= '9'] => true,
        _ => false,
    };

    public bool Exists(string name) => File.Exists(PathOf(Clean(name)));

    /// <summary>Writes the current settings as <paramref name="name"/>. Null on success, else the problem.</summary>
    public string? Save(string name)
    {
        name = Clean(name);
        if (name.Length == 0) return "Type a name first.";
        try
        {
            Directory.CreateDirectory(Folder);
            if (File.Exists(PathOf(name)))
            {
                var old = FileLimits.ReadText(PathOf(name), FileLimits.ConfigBytes, "config");
                if (Migration.NewerSchema(JsonNode.Parse(old) as JsonObject, Version) is { } problem) return problem;
            }
            // A unique temp file, flushed to disk, then renamed: atomic and durable, like the settings file.
            Persistence.BackgroundWriter.WriteFile(PathOf(name), FileLimits.CheckedText(Document().ToJsonString(new JsonSerializerOptions { WriteIndented = true }), FileLimits.ConfigBytes, "config"));
            Refresh();
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return error.Message;
        }
    }

    /// <summary>Puts the config's settings into the menu. Null on success, else the problem.</summary>
    public string? Load(string name)
    {
        try
        {
            return Apply(Persistence.FileLimits.ReadText(PathOf(Clean(name)), Persistence.FileLimits.ConfigBytes, "config"));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return error.Message;
        }
    }

    public string? Delete(string name)
    {
        try
        {
            File.Delete(PathOf(Clean(name)));
            Refresh();
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return error.Message;
        }
    }

    /// <summary>The current settings as one line of JSON, for the clipboard.</summary>
    public string Export() => Document().ToJsonString();

    /// <summary>Reads settings from JSON text (an exported config). Null on success, else the problem.</summary>
    public string? Apply(string text)
    {
        try
        {
            if (JsonNode.Parse(text) is not JsonObject document || document["settings"] is not JsonObject)
                return "That isn't a config.";
            if (Migration.NewerSchema(document, Version) is { } problem) return problem;
            document = Upgrade(document);
            if (document["settings"] is not JsonObject settings)
                return "That isn't a config.";
            var read = SettingsJson.Read(rows(), settings);
            changes?.CheckAndSettle(ChangeReason.Config);
            return read > 0 ? null : "Nothing in it matches these settings.";
        }
        catch (JsonException)
        {
            return "That isn't a config.";
        }
    }

    // A config from an older SettingsVersion goes through the developer's OnMigrate first.
    private JsonObject Upgrade(JsonObject document) => Migration.Upgrade(document, Version, Migrate)!;

    private JsonObject Document() => new() { ["version"] = Version, ["settings"] = SettingsJson.Write(rows()) };

    private string PathOf(string name) => Path.Combine(Folder, name + ".json");

    private void Refresh() => _stale = true;
}
