using System.Text.Json;
using System.Text.Json.Nodes;
using Laniakea.Persistence;

namespace Laniakea.Configs;

internal sealed partial class ConfigStore
{
    /// <summary>Saves as a new config only. Null on success, else the problem.</summary>
    public string? Save(string name)
    {
        name = Clean(name);
        if (name.Length == 0) return "Type a name first.";
        return SaveFile(PathOf(name), existing: false);
    }

    /// <summary>Overwrites the selected config without normalizing its existing filename.</summary>
    internal string? SaveExisting(string name, string? expected = null) => IsExistingName(name)
        ? SaveFile(PathOf(name), existing: true, expected: expected) : "That isn't a config filename.";

    // The confirmation belongs to the exact content shown on the first click.
    internal string Revision(string name)
    {
        if (!IsExistingName(name)) throw new IOException("Invalid config name.");
        return Fingerprint(FileLimits.ReadText(PathOf(name), FileLimits.ConfigBytes, "config"));
    }

    private static string Fingerprint(string text) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));

    private string? SaveFile(string path, bool existing, string? expected = null)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string? old = null;
            if (existing)
            {
                old = FileLimits.ReadText(path, FileLimits.ConfigBytes, "config");
                var json = JsonNode.Parse(old, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false });
                if (json is not JsonObject document) return "Cannot replace an invalid config.";
                if (Migration.NewerSchema(document, Version) is { } problem) return problem;
                if (document["settings"] is not JsonObject)
                    return "Missing or invalid settings. Save under a new name.";
                if (expected is not null && Fingerprint(old) != expected)
                    return "This config changed since confirmation. Reload it and try again.";
            }
            else if (File.Exists(path)) return AlreadyExists(path);

            // Make the destination's existence requirement part of the actual
            // atomic operation. It can change while preparing the document.
            var text = FileLimits.CheckedText(Document().ToJsonString(new JsonSerializerOptions { WriteIndented = true }), FileLimits.ConfigBytes, "config");
            // Keep callbacks outside the lock. Other instances may have saved
            // while Document() ran. Refuse stale edits even at the same schema.
            using var lease = Acquire(path);
            if (existing)
            {
                if (FileLimits.ReadText(path, FileLimits.ConfigBytes, "config") != old)
                    return "This config changed while saving. Reload it and try again.";
                BackgroundWriter.ReplaceFile(path, text);
            }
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
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or InvalidOperationException)
        {
            return error.Message;
        }
    }

    private static string AlreadyExists(string path) =>
        $"A config named \"{Path.GetFileNameWithoutExtension(path)}\" already exists. Choose it or use another name.";

    // CreateNew never removes an existing file. A competing writer fails
    // immediately rather than blocking the UI thread.
    private static FileStream Acquire(string path) =>
        new(path + ".lock", FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
}
