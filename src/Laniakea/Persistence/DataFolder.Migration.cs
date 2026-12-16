namespace Laniakea.Persistence;

// Copy old files without modifying the source or overwriting the destination.
// A durable marker separates an incomplete copy from an intentional later deletion.
internal static partial class DataFolder
{
    public static void MigratePerUser(string title, RuntimeIdentity identity, string? requiredSettings = null)
    {
        var target = PerUser(title, identity);
        foreach (var source in LegacyPerUserFolders(title, target))
            MigrateLegacyFolder(source, target, requiredSettings);
    }

    internal static void MigrateLegacyFolder(string source, string target, string? requiredSettings)
    {
        if (requiredSettings is not null && Path.IsPathRooted(requiredSettings)) requiredSettings = null;
        CopyOnce(source, target, allowEmptyDirectory: true,
            requireComplete: requiredSettings is not null, requiredChild: requiredSettings);
    }

    internal static IEnumerable<string> LegacyPerUserFolders(string title, string target)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var name = SafeName(title);
        if (name.Length == 0) yield break;
        var folder = Path.Combine(local, name);
        if (!string.Equals(target, folder, StringComparison.OrdinalIgnoreCase)) yield return folder;
    }

    private static void CopyOnce(string from, string to, bool allowEmptyDirectory = false, bool requireComplete = false, string? requiredChild = null)
    {
        from = Path.TrimEndingDirectorySeparator(Path.GetFullPath(from));
        to = Path.TrimEndingDirectorySeparator(Path.GetFullPath(to));
        if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase) ||
            to.StartsWith(from + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return;

        var marker = to + ".laniakea-migration";
        string? requiredSource = null;
        var requiredSettled = false;
        void SettleRequired()
        {
            if (requiredChild is null || requiredSettled) return;
            requiredSource = CombineRoot(from, requiredChild);
            CopyOnce(requiredSource, CombineRoot(to, requiredChild), requireComplete: true);
            requiredSettled = true;
        }

        try
        {
            var status = File.Exists(marker) ? File.ReadAllText(marker) : null;
            if (status == "settings-pending")
            {
                if (requiredChild is null) return; // a session without autosave must not consume this retry
                SettleRequired();
                BackgroundWriter.WriteFile(marker, "done");
                return;
            }
            if (status is not null and not "pending") return;
            var pending = status == "pending";
            if (pending) SettleRequired();
            var attributes = SourceAttributes(from);
            if (attributes is null)
            {
                if (pending && requireComplete && !requiredSettled) throw new IOException("The previous data location is unavailable.");
                return;
            }

            var isDirectory = (attributes.Value & FileAttributes.Directory) != 0;
            if (!pending)
            {
                var occupied = File.Exists(to) || (Directory.Exists(to) &&
                    (!allowEmptyDirectory || Directory.EnumerateFileSystemEntries(to).Any()));
                if (occupied)
                {
                    // A nonempty root can contain just a log or shipped asset. Settle
                    // missing settings without resurrecting optional files in that root.
                    if (isDirectory && requiredChild is not null && !File.Exists(CombineRoot(to, requiredChild)))
                    {
                        BackgroundWriter.WriteFile(marker, "settings-pending");
                        SettleRequired();
                    }
                    BackgroundWriter.WriteFile(marker, "done");
                    return;
                }
                BackgroundWriter.WriteFile(marker, "pending");
            }

            if (isDirectory)
            {
                SettleRequired();

                // Settings are settled now. An unavailable optional sibling can
                // leave the folder journal pending but must not block startup.
                try { CopyTree(from, to, requiredSource); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return; }
            }
            else CopyMissingFile(from, to);
            BackgroundWriter.WriteFile(marker, "done");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Loading defaults at the new path would let autosave supersede the
            // old data before a retry. Abort this startup instead.
            if (requireComplete && !requiredSettled)
                throw new IOException($"Couldn't finish moving data from {from} to {to}. The old data was kept; retry after resolving the file error.", error);
            // Optional folders can still fill missing pieces on the next start.
        }
    }

    private static FileAttributes? SourceAttributes(string source)
    {
        try { return File.GetAttributes(source); }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    private static void CopyTree(string from, string to, string? requiredSource)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
            if (!string.Equals(file, requiredSource, StringComparison.OrdinalIgnoreCase))
                CopyMissingFile(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (var folder in Directory.EnumerateDirectories(from))
        {
            // Junctions/symlinks can point outside the tree or back to an ancestor.
            if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) == 0)
                CopyTree(folder, Path.Combine(to, Path.GetFileName(folder)), requiredSource);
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
