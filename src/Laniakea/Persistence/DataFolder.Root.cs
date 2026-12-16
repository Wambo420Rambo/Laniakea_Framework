namespace Laniakea.Persistence;

// Files under an explicit DataDirectory: no marker, no write check, no per-user
// fallback. The root is the app's choice; a path can never leave it.
internal static partial class DataFolder
{
    internal static string CombineRoot(string root, string path)
    {
        var absoluteRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var target = Path.GetFullPath(Path.Combine(absoluteRoot, path));
        var prefix = absoluteRoot.EndsWith(Path.DirectorySeparatorChar)
            ? absoluteRoot
            : absoluteRoot + Path.DirectorySeparatorChar;
        if (!target.Equals(absoluteRoot, StringComparison.OrdinalIgnoreCase)
            && !target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"The path \"{path}\" would leave DataDirectory \"{root}\".");
        return target;
    }

    private static string ResolveRoot(string path, string exeFolder, string root, bool shipped, string shippedManifestName, bool requireComplete)
    {
        var target = CombineRoot(root, path);
        Directory.CreateDirectory(root);
        var source = Path.Combine(exeFolder, path);
        if (shipped) ShippedFiles.Sync(source, target, shippedManifestName);
        else CopyOnce(source, target, requireComplete: requireComplete);
        return target;
    }
}
