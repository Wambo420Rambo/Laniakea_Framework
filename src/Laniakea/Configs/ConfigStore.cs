using System.Text.Json;
using System.Text.Json.Nodes;
using Laniakea.Lists;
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

    // A name from the list is a filename without its extension, not input for
    // a new name. Rewriting it could select a different existing file.
    internal static bool IsExistingName(string? name) =>
        !string.IsNullOrEmpty(name) && name is not ("." or "..") &&
        name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
        !name.Contains('/') && !name.Contains('\\') && !name.Contains(':') &&
        !IsDeviceName(name.Split('.', 2)[0].TrimEnd());

    public bool Exists(string name) => IsExistingName(name) && File.Exists(PathOf(name));

    /// <summary>Saves as a new config only. Null on success, else the problem.</summary>
    public string? Save(string name)
    {
        name = Clean(name);
        if (name.Length == 0) return "Type a name first.";
        return SaveFile(PathOf(name), existing: false);
    }

    /// <summary>Overwrites the selected config without normalizing its existing filename.</summary>
    internal string? SaveExisting(string name) => IsExistingName(name)
        ? SaveFile(PathOf(name), existing: true) : "That isn't a config filename.";

    private string? SaveFile(string path, bool existing)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            if (existing)
            {
                var old = FileLimits.ReadText(path, FileLimits.ConfigBytes, "config");
                var json = JsonNode.Parse(old, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false });
                if (Migration.NewerSchema(json as JsonObject, Version) is { } problem) return problem;
            }
            else if (File.Exists(path)) return AlreadyExists(path);

            // Make the destination's existence requirement part of the actual
            // atomic operation. It can change while preparing the document.
            var text = FileLimits.CheckedText(Document().ToJsonString(new JsonSerializerOptions { WriteIndented = true }), FileLimits.ConfigBytes, "config");
            if (existing) BackgroundWriter.ReplaceFile(path, text);
            else BackgroundWriter.WriteFile(path, text, overwrite: false);
            Refresh();
            return null;
        }
        catch (FileNotFoundException) when (existing)
        {
            return "That config no longer exists.";
        }
        catch (IOException) when (!existing && File.Exists(path))
        {
            return AlreadyExists(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return error.Message;
        }
    }

    private static string AlreadyExists(string path) =>
        $"A config named \"{Path.GetFileNameWithoutExtension(path)}\" already exists. Choose it or use another name.";

    /// <summary>Puts the config's settings into the menu. Null on success, else the problem.</summary>
    public string? Load(string name, Action? blockedList = null)
    {
        if (!IsExistingName(name)) return "That isn't a config filename.";
        try
        {
            return Apply(FileLimits.ReadText(PathOf(name), FileLimits.ConfigBytes, "config"), blockedList);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return error.Message;
        }
    }

    public string? Delete(string name)
    {
        if (!IsExistingName(name)) return "That isn't a config filename.";
        try
        {
            var path = PathOf(name);
            if (!File.Exists(path)) return "That config no longer exists.";
            File.Delete(path);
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
    public string? Apply(string text, Action? blockedList = null)
    {
        try
        {
            if (JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false }) is not JsonObject document) return "That isn't a config.";
            if (Migration.ReadConfigSettings(document, Version, Migrate, out var settings) is { } problem) return problem;
            var blocked = false;
            var read = SettingsJson.Read(rows(), settings, changes, blockedLiveConfigList: () => blocked = true);
            changes?.CheckAndSettle(ChangeReason.Config);
            if (blocked && read > 0) blockedList?.Invoke();
            return read > 0 ? null : blocked ? ListProjection.LocalOnly : "Nothing in it matches these settings.";
        }
        catch (JsonException)
        {
            return "That isn't a config.";
        }
    }

    private JsonObject Document() => new() { ["version"] = Version, ["settings"] = SettingsJson.Write(rows()) };

    private string PathOf(string name) => Path.Combine(Folder, name + ".json");

    private void Refresh() => _stale = true;
}
