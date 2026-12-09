namespace Laniakea.Persistence;

// Moving a user's data from the names older versions used. Old files are read
// and copied; nothing is deleted. A copy is only made while the new place is
// still empty, so a removed file is not brought back on the next start.
internal static partial class DataFolder
{
    /// <summary>
    /// Copies <c>%LOCALAPPDATA%&lt;old title&gt;</c> into the app's per-user folder, when that
    /// folder is still empty. A moved app id, a new default title or a renamed
    /// per-user folder keeps its settings this way.
    /// </summary>
    public static void MigratePerUser(string title, RuntimeIdentity identity)
    {
        var target = PerUser(title, identity);
        try
        {
            if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any()) return;
            foreach (var source in LegacyPerUserFolders(title, target))
            {
                if (!Directory.Exists(source)) continue;
                Directory.CreateDirectory(target);
                CopyTree(source, target);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // An unreadable old folder stays as it is; the new one starts fresh.
        }
    }

    internal static IEnumerable<string> LegacyPerUserFolders(string title, string target)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { target };
        var name = SafeName(title);
        if (name.Length == 0) yield break;
        var folder = Path.Combine(local, name);
        if (seen.Add(folder)) yield return folder;
    }

    // A settings file or configs folder from before (next to the exe) is taken along once.
    private static void CopyOnce(string from, string to)
    {
        try
        {
            if (File.Exists(from) && !File.Exists(to))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(from, to);
            }
            else if (Directory.Exists(from) && !Directory.Exists(to))
            {
                Directory.CreateDirectory(to);
                foreach (var file in Directory.EnumerateFiles(from))
                    File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Reading the old copy failed: start fresh in the per-user folder.
        }
    }

    // Every missing file and folder, keeping names and never overwriting the target.
    private static void CopyTree(string from, string to)
    {
        foreach (var folder in Directory.EnumerateDirectories(from))
            CopyTree(folder, Path.Combine(to, Path.GetFileName(folder)));
        foreach (var file in Directory.EnumerateFiles(from))
        {
            var target = Path.Combine(to, Path.GetFileName(file));
            if (!File.Exists(target)) File.Copy(file, target);
        }
    }
}
