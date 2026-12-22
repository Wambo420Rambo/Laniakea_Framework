using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Laniakea.Model;

namespace Laniakea.Persistence;

// Reading the file at start.
internal sealed partial class SettingsFile
{
    /// <summary>Reads the file into the settings object, if it exists. Returns how many settings were loaded.</summary>
    public int Load()
    {
        if (Path is null) return 0;

        try
        {
            string text;
            try
            {
                text = FileLimits.ReadText(Path, FileLimits.SettingsBytes, "settings file");
            }
            catch (Exception missing) when (missing is FileNotFoundException or DirectoryNotFoundException)
            {
                return 0;
            }

            if (JsonNode.Parse(text,
                    documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false }) is not JsonObject input)
                throw new JsonException("The settings file must contain a JSON object.");
            if (Migration.NewerSchema(input, Version) is { } problem)
            {
                _readOnly = true;
                LoadProblem = problem;
                return 0;
            }

            var document = Upgrade(input);
            // A section of the wrong type ("settings": []) is a damaged file, not an empty
            // one: read as empty, the next save would replace what it held.
            foreach (var section in Sections)
                if (document?[section] is { } node && node is not JsonObject)
                    throw new JsonException($"\"{section}\" must be a JSON object, not {node.GetValueKind().ToString().ToLowerInvariant()}.");
            _unreadable.Clear();
            var loaded = 0;
            foreach (var store in Stores)
                if (document?[store] is JsonObject saved)
                    loaded += SettingsJson.Read(Rows(store), saved, unreadable: RememberUnreadable);
            var window = document?["window"] as JsonObject;
            WindowSize = ReadWindowSize(window);
            WindowPosition = ReadWindowPosition(window);
            if (document?["values"] is JsonObject values) Values.Read(values);
            _hasFile = true;
            changes?.CheckAndSettle(ChangeReason.Load); // an OnChange's follow-up changes belong to the load too
            return loaded;
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            LoadProblem = $"Couldn't read {System.IO.Path.GetFileName(Path)}: {error.Message}";
            if (error is JsonException or FileLimits.TooLargeException)
                KeepBrokenFile();
            else
            {
                // A sharing violation or denied read says nothing about the contents.
                _readOnly = true;
                LoadProblem += " Saving is disabled for this session.";
            }
            return 0;
        }
    }

    // A file from an older SettingsVersion goes through the developer's OnMigrate first.
    private JsonObject? Upgrade(JsonObject? document) => Migration.Upgrade(document, Version, Migrate);

    // The next save would overwrite the unreadable file and every setting in it,
    // so it is moved aside first: settings.json -> settings.bad.json.
    // An earlier copy is never overwritten: the next one is
    // settings.bad-20261207-231500.json (a failing OnMigrate fails on every
    // start, and the first copy is the one that still has the user's settings).
    private void KeepBrokenFile()
    {
        var copy = BrokenCopyName(Path!, DateTime.Now);
        try
        {
            File.Move(Path!, copy, overwrite: false);
            BrokenCopy = copy;
            LoadProblem += $" It was kept as {System.IO.Path.GetFileName(copy)}.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _readOnly = true; // Never replace a file we failed to back up.
            LoadProblem += $" It couldn't be moved aside either ({error.Message}).";
        }
    }

    /// <summary>A free name for the moved-aside file: name.bad.json, else name.bad-yyyyMMdd-HHmmss(-n).json.</summary>
    internal static string BrokenCopyName(string path, DateTime now)
    {
        var extension = System.IO.Path.GetExtension(path);
        var first = System.IO.Path.ChangeExtension(path, ".bad" + extension);
        if (!File.Exists(first)) return first;
        var stamped = System.IO.Path.ChangeExtension(path, $".bad-{now:yyyyMMdd-HHmmss}");
        var copy = stamped + extension;
        for (var n = 2; File.Exists(copy); n++) copy = $"{stamped}-{n}{extension}";
        return copy;
    }

    private static Vector2? ReadWindowSize(JsonObject? window)
    {
        try
        {
            if (window?["width"]?.GetValue<float>() is { } width && window["height"]?.GetValue<float>() is { } height
                && float.IsFinite(width) && float.IsFinite(height) && width > 0 && height > 0)
                return new Vector2(width, height);
        }
        catch (Exception error) when (error is InvalidOperationException or FormatException)
        {
            // A hand-edited size that isn't a number: keep the theme's.
        }

        return null;
    }

    private static Vector2? ReadWindowPosition(JsonObject? window)
    {
        try
        {
            if (window?["x"]?.GetValue<float>() is { } x && window["y"]?.GetValue<float>() is { } y
                && float.IsFinite(x) && float.IsFinite(y))
                return new Vector2(x, y);
        }
        catch (Exception error) when (error is InvalidOperationException or FormatException)
        {
            // A hand-edited position that isn't a number: centre the menu.
        }

        return null;
    }

    private static readonly string[] Stores = [Model.Rows.UserStore, Model.Rows.MenuStore];
    private static readonly string[] Sections = [.. Stores, "values", "window"];
}
