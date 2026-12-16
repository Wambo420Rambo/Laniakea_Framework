namespace Laniakea.Persistence;

// Copy old files without modifying the source or overwriting the destination.
// A durable marker separates an incomplete copy from an intentional later deletion.
internal static partial class DataFolder
{
    public static void MigratePerUser(string title, RuntimeIdentity identity)
    {
        var target = PerUser(title, identity);
        foreach (var source in LegacyPerUserFolders(title, target))
            CopyOnce(source, target, allowEmptyDirectory: true);
    }

    internal static IEnumerable<string> LegacyPerUserFolders(string title, string target)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var name = SafeName(title);
        if (name.Length == 0) yield break;
        var folder = Path.Combine(local, name);
        if (!string.Equals(target, folder, StringComparison.OrdinalIgnoreCase)) yield return folder;
    }

    private static void CopyOnce(string from, string to, bool allowEmptyDirectory = false)
    {
        from = Path.TrimEndingDirectorySeparator(Path.GetFullPath(from));
        to = Path.TrimEndingDirectorySeparator(Path.GetFullPath(to));
        if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase) ||
            to.StartsWith(from + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return;

        var marker = to + ".laniakea-migration";
        try
        {
            var isDirectory = Directory.Exists(from);
            if (!isDirectory && !File.Exists(from)) return;
            if (File.Exists(marker))
            {
                if (File.ReadAllText(marker) != "pending") return;
            }
            else
            {
                var occupied = File.Exists(to) || (Directory.Exists(to) &&
                    (!allowEmptyDirectory || Directory.EnumerateFileSystemEntries(to).Any()));
                BackgroundWriter.WriteFile(marker, occupied ? "done" : "pending");
                if (occupied) return;
            }

            if (isDirectory) CopyTree(from, to);
            else CopyMissingFile(from, to);
            BackgroundWriter.WriteFile(marker, "done");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A pending marker allows the next start to fill in the missing pieces.
        }
    }

    private static void CopyTree(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
            CopyMissingFile(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (var folder in Directory.EnumerateDirectories(from))
        {
            // Junctions/symlinks can point outside the tree or back to an ancestor.
            if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) == 0)
                CopyTree(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }

    private static void CopyMissingFile(string source, string destination)
    {
        if (File.Exists(destination) || (File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0) return;
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = BackgroundWriter.TemporaryPath(destination);
        try
        {
            using (var input = File.OpenRead(source))
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output);
                output.Flush(flushToDisk: true);
            }
            try { File.Move(temporary, destination, overwrite: false); }
            catch (IOException) when (File.Exists(destination)) { }
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}
