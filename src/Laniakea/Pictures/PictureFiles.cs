using System.Security.Cryptography;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// Where picked pictures live. A picked picture is copied next to the exe or
/// into <c>PictureFolder</c> as <c>&lt;base name&gt;.&lt;ext&gt;</c>
/// (<c>app-avatar.png</c>) and saved by that file name only, so the settings
/// file holds no personal paths and the picture survives the original being
/// moved. A full path still works; <c>StorePickedPictures = false</c> saves
/// the picked path instead of copying.
/// </summary>
internal static class PictureFiles
{
    private static string Prefix => Host.LaniakeaContext.Current.PicturePrefix;

    private static string Folder => Host.LaniakeaContext.Current.PictureFolder;

    /// <summary>The profile picture's base name.</summary>
    public static string Avatar => Prefix + "-avatar";

    /// <summary>
    /// The full path for a saved picture value. A network or device path
    /// (<c>\\server\share\…</c>, <c>\\?\…</c>) is refused (null): a picture value can
    /// come from a stranger's config code, and opening a network path would send
    /// the user's Windows login to that server.
    /// </summary>
    public static string? Resolve(string? picture)
    {
        if (string.IsNullOrWhiteSpace(picture) || IsRemote(picture)) return null;
        if (Path.IsPathRooted(picture)) return picture;
        var name = Path.GetFileName(picture);
        var current = Path.Combine(Folder, name);
        if (File.Exists(current) || Folder == AppContext.BaseDirectory) return current;
        var legacy = Path.Combine(AppContext.BaseDirectory, name); // a copy from before PictureFolder
        return File.Exists(legacy) ? legacy : current;
    }

    /// <summary>
    /// True for a UNC, device or URL-like path: anything not a plain local file.
    /// Windows reads <c>/</c> as <c>\</c>, so <c>/\server\share</c> is a UNC path too.
    /// </summary>
    internal static bool IsRemote(string path)
    {
        var text = path.Trim();
        if (text.Contains("://", StringComparison.Ordinal)) return true;
        text = text.Replace('/', '\\');
        if (text.StartsWith(@"\\", StringComparison.Ordinal)) return true;
        try
        {
            return Path.IsPathRooted(text) && Path.GetFullPath(text).StartsWith(@"\\", StringComparison.Ordinal);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return true; // not a path Windows can open as a local file
        }
    }

    internal static string? KeepProfile(string source) => KeepSnapshot(source, Avatar);

    internal static string? KeepSnapshot(string source, string baseName)
    {
        if (IsRemote(source)) return null;
        return Host.LaniakeaContext.Current.StorePickedPictures ? StoreSnapshot(source, Folder, baseName) : source;
    }

    // Settings, Undo and saved configs may all refer to older copies. Never
    // mutate or remove a previously published asset; identical picks reuse it.
    internal static string? StoreProfile(string source, string folder, string baseName) =>
        StoreSnapshot(source, folder, baseName);

    internal static string? StoreSnapshot(string source, string folder, string baseName)
    {
        try
        {
            using var input = File.OpenRead(source);
            var length = input.Length;
            if (length is <= 0 or > Textures.MaxFileBytes) return null;
            var bytes = new byte[(int)length];
            input.ReadExactly(bytes);
            if (input.ReadByte() != -1) return null;

            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            var name = $"{baseName}-{hash}{Path.GetExtension(source).ToLowerInvariant()}";
            var target = Path.Combine(folder, name);
            if (!File.Exists(target))
            {
                try { BackgroundWriter.WriteFile(target, bytes, overwrite: false); }
                catch (IOException) when (File.Exists(target)) { }
            }
            return name;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Copies <paramref name="source"/> into the picture folder and returns the value to save.</summary>
    public static string Store(string source) => Store(source, Folder, Avatar);

    /// <summary>Copies <paramref name="source"/> into the picture folder under <paramref name="baseName"/>.</summary>
    public static string Store(string source, string baseName) => Store(source, Folder, baseName);

    /// <summary>
    /// Copies <paramref name="source"/> into <paramref name="targetFolder"/> as
    /// <paramref name="baseName"/> and returns the value to save. If the copy
    /// fails, the original's full path is returned instead.
    /// </summary>
    public static string Store(string source, string targetFolder, string baseName)
    {
        var name = baseName + Path.GetExtension(source).ToLowerInvariant();
        var target = Path.Combine(targetFolder, name);
        try
        {
            Directory.CreateDirectory(targetFolder);
            if (!string.Equals(Path.GetFullPath(source), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                File.Copy(source, target, overwrite: true);
            RemoveOtherCopies(targetFolder, baseName, keep: name);
            return name;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return source;
        }
    }

    /// <summary>Deletes the copy in the picture folder, if <paramref name="picture"/> is one (Remove).</summary>
    public static void Delete(string? picture) => Delete(picture, Avatar);

    /// <summary>Deletes the copy in the picture folder, if <paramref name="picture"/> is one (Remove).</summary>
    public static void Delete(string? picture, string baseName)
    {
        if (picture is null || Path.IsPathRooted(picture) || !IsOurs(picture, baseName)) return;
        var name = Path.GetFileName(picture);
        TryDelete(Path.Combine(Folder, name));
        if (Folder != AppContext.BaseDirectory) TryDelete(Path.Combine(AppContext.BaseDirectory, name));
    }

    /// <summary>"app-background" for the member <c>Background</c>: a safe file name per picture row.</summary>
    public static string BaseNameFor(string member)
    {
        var safe = new string(member.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        return Prefix + "-" + (safe.Length > 0 ? safe : "picture");
    }

    // A previous picture with another extension (app-avatar.jpg after picking a .png).
    private static void RemoveOtherCopies(string folder, string baseName, string keep)
    {
        foreach (var file in Directory.EnumerateFiles(folder, baseName + ".*"))
            if (!string.Equals(Path.GetFileName(file), keep, StringComparison.OrdinalIgnoreCase))
                TryDelete(file);
    }

    // The picture is ours when it carries the current name.
    private static bool IsOurs(string picture, string baseName) => Matches(picture, baseName);

    private static bool Matches(string picture, string baseName) =>
        Path.GetFileNameWithoutExtension(picture).Equals(baseName, StringComparison.OrdinalIgnoreCase);


    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}
