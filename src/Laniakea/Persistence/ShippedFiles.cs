using System.Security.Cryptography;

namespace Laniakea.Persistence;

/// <summary>
/// Keeps a per-user copy of a folder the app ships (themes) up to date with the
/// exe folder. A file that is new next to the exe is copied; a
/// file that changed there replaces the per-user copy only when the user didn't
/// edit that copy. A manifest (<see cref="ManifestName"/>) remembers the hash of
/// each file as it was copied, which is how an edit is told from an update.
/// Files the user added are never touched.
/// </summary>
internal static class ShippedFiles
{
    public const string ManifestName = ".app-shipped";

    public static void Sync(string from, string to) => Sync(from, to, ManifestName);

    public static void Sync(string from, string to, string manifestName)
    {
        Sync(from, to, manifestName, (path, stream) => BackgroundWriter.CopyFile(path, stream, overwrite: true),
            BackgroundWriter.WriteFile);
    }

    internal static void Sync(string from, string to, string manifestName, Action<string, Stream> publishAsset,
        Action<string, string> publishManifest)
    {
        try
        {
            if (!Directory.Exists(from)) return;
            Directory.CreateDirectory(to);
            var manifestPath = Path.Combine(to, manifestName);
            var pendingPath = manifestPath + ".pending";
            var copied = Read(manifestPath);
            var pending = Read(pendingPath);
            var changed = false;

            // A previous launch may have installed a file, then failed before
            // publishing the manifest. Only the exact installed bytes count.
            foreach (var (name, hash) in pending)
            {
                if (name is "" or "." or ".." || name != Path.GetFileName(name) || Path.IsPathRooted(name)) continue;
                var target = Path.Combine(to, name);
                if (File.Exists(target) && Hash(target) == hash)
                    changed |= Note(copied, name, hash);
            }
            // Commit recovered provenance before reusing a journal entry for
            // another packaged revision. That revision may be interrupted too.
            if (changed)
            {
                publishManifest(manifestPath, Serialize(copied));
                changed = false;
            }
            foreach (var source in Directory.EnumerateFiles(from))
            {
                var name = Path.GetFileName(source);
                if (name.Equals(manifestName, StringComparison.OrdinalIgnoreCase) ||
                    name.Equals(Path.GetFileName(pendingPath), StringComparison.OrdinalIgnoreCase)) continue;
                var target = Path.Combine(to, name);
                using var input = File.OpenRead(source);
                var shippedHash = Convert.ToHexString(SHA256.HashData(input));
                if (File.Exists(target))
                {
                    var current = Hash(target);
                    if (current == shippedHash)
                    {
                        changed |= Note(copied, name, shippedHash);
                        continue;
                    }

                    // The user's own file, or one they edited: leave it.
                    if (!copied.TryGetValue(name, out var last) || last != current) continue;
                }

                if (Note(pending, name, shippedHash)) BackgroundWriter.WriteFile(pendingPath, Serialize(pending));
                input.Position = 0;
                publishAsset(target, input);
                changed |= Note(copied, name, shippedHash);
            }

            if (changed) publishManifest(manifestPath, Serialize(copied));
            if (pending.Count != 0) File.Delete(pendingPath);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // An interrupted asset or manifest update leaves the journal for a later sync.
        }
    }

    private static string Serialize(Dictionary<string, string> entries) =>
        string.Join("\n", entries.Select(pair => pair.Key + "\t" + pair.Value)) + "\n";

    private static bool Note(Dictionary<string, string> copied, string name, string hash)
    {
        if (copied.TryGetValue(name, out var known) && known == hash) return false;
        copied[name] = hash;
        return true;
    }

    private static Dictionary<string, string> Read(string manifest)
    {
        var copied = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(manifest)) return copied;
        foreach (var line in File.ReadLines(manifest))
            if (line.Split('\t') is [var name, var hash]) copied[name] = hash;
        return copied;
    }

    private static string Hash(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
