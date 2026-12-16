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
            var copied = Read(manifestPath);
            var changed = false;
            foreach (var source in Directory.EnumerateFiles(from))
            {
                var name = Path.GetFileName(source);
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

                input.Position = 0;
                publishAsset(target, input);
                changed |= Note(copied, name, shippedHash);
            }

            if (changed) publishManifest(manifestPath, string.Join("\n", copied.Select(pair => pair.Key + "\t" + pair.Value)) + "\n");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Can't read or update the shipped files: the per-user copy stays as it is.
        }
    }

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
