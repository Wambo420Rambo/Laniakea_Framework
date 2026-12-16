using System.Security.Cryptography;
using System.Text;

namespace Laniakea.Persistence;

/// <summary>
/// Where relative paths of files Laniakea UI writes (settings file, configs folder,
/// log file) end up. Next to the exe, as before, when that folder is
/// writable. When it isn't (an app installed under Program Files), the
/// per-user folder (see <see cref="RuntimeIdentity.LocalAppDataFolder"/>) is
/// used instead, so saving works; a settings file or configs that already sit
/// next to the exe are copied there once, so nothing the user had is lost.
/// Rooted paths are used as given.
/// <para>The choice sticks: once the per-user folder was used, a marker file
/// (<see cref="MarkerName"/>) is left there and that folder is used from then
/// on, even when the exe folder is writable on a later start (the app run as
/// administrator). Otherwise an elevated start would read and write a
/// second, separate set of settings next to the exe. The marker lists the exe
/// folders it is for, so another app with the same title (a portable copy, or
/// a project that kept the default title) still uses its own exe folder.</para>
/// </summary>
internal static partial class DataFolder
{
    /// <summary>
    /// The full path for <paramref name="path"/> (a file or folder name, or a rooted path),
    /// and, when it is the per-user folder, the marker written and old files copied there.
    /// </summary>
    public static string Resolve(string path, string title, bool shipped = false) =>
        Resolve(path, title, RuntimeIdentity.Default, shipped);

    /// <inheritdoc cref="Resolve(string, string, bool)"/>
    public static string Resolve(string path, string title, RuntimeIdentity identity, bool shipped = false, string? root = null, bool requireComplete = false, Action<bool>? onSelected = null) =>
        Resolve(path, AppContext.BaseDirectory, PerUser(title, identity), folder => IsWritable(folder, identity.WriteProbePrefix),
            shipped, identity.DataMarkerName, identity.ShippedManifestName, root, requireComplete, onSelected);

    /// <summary>
    /// The same path as <see cref="Resolve(string, string, bool)"/>, but nothing is written
    /// or copied (only the exe folder's write check runs): building an app writes
    /// nothing, starting it does (<c>LaniakeaOptions.SettleFiles</c>).
    /// </summary>
    public static string Locate(string path, string title) => Locate(path, title, RuntimeIdentity.Default);

    /// <inheritdoc cref="Locate(string, string)"/>
    public static string Locate(string path, string title, RuntimeIdentity identity, string? root = null) =>
        Locate(path, AppContext.BaseDirectory, PerUser(title, identity), folder => IsWritable(folder, identity.WriteProbePrefix),
            identity.DataMarkerName, root);

    internal static string Locate(string path, string exeFolder, string perUserFolder, Func<string, bool> writable) =>
        Locate(path, exeFolder, perUserFolder, writable, MarkerName);

    internal static string Locate(string path, string exeFolder, string perUserFolder, Func<string, bool> writable, string markerName, string? root = null)
    {
        if (Path.IsPathRooted(path)) return path;
        if (root is not null) return CombineRoot(root, path);
        return !Marked(markerName, perUserFolder, exeFolder) && writable(exeFolder)
            ? Path.Combine(exeFolder, path)
            : Path.Combine(perUserFolder, path);
    }

    /// <summary>The same, with the two candidate folders and the writable check given (the test seam).</summary>
    /// <param name="shipped">
    /// A folder the app ships and may update (themes): files that are new or
    /// changed next to the exe are copied again on each start, unless the user
    /// edited the per-user copy. Otherwise the folder is the user's
    /// data and is copied only once.
    /// </param>
    internal static string Resolve(string path, string exeFolder, string perUserFolder, Func<string, bool> writable, bool shipped = false) =>
        Resolve(path, exeFolder, perUserFolder, writable, shipped, MarkerName, ShippedFiles.ManifestName);

    internal static string Resolve(string path, string exeFolder, string perUserFolder, Func<string, bool> writable,
        bool shipped, string markerName, string shippedManifestName, string? root = null, bool requireComplete = false,
        Action<bool>? onSelected = null)
    {
        // Tell startup which storage is actually selected, before copying.
        // Old per-user settings can then migrate first without a second probe.
        if (Path.IsPathRooted(path) || root is not null)
        {
            onSelected?.Invoke(false);
            return Path.IsPathRooted(path) ? path : ResolveRoot(path, exeFolder, root!, shipped, shippedManifestName, requireComplete);
        }
        var beside = Path.Combine(exeFolder, path);
        var marker = Path.Combine(perUserFolder, markerName);
        var usePerUser = Marked(markerName, perUserFolder, exeFolder) || !writable(exeFolder);
        onSelected?.Invoke(usePerUser);
        if (!usePerUser) return beside;
        var moved = Path.Combine(perUserFolder, path);
        Remember(marker, exeFolder);
        if (shipped) ShippedFiles.Sync(beside, moved, shippedManifestName);
        else CopyOnce(beside, moved, requireComplete: requireComplete);
        return moved;
    }

    /// <summary>The file in the per-user folder that says "this app keeps its files here".</summary>
    public const string MarkerName = ".app-data";

    private const string MarkerHeader =
        "This file keeps the app's settings in the folders below here. Delete it to go back to the exe folder when it is writable.";

    // True when the marker names this exe folder (one folder per line after the header).
    internal static bool Marks(string marker, string exeFolder)
    {
        try
        {
            if (!File.Exists(marker)) return false;
            var mine = Normal(exeFolder);
            return File.ReadLines(marker).Skip(1).Any(line => string.Equals(Normal(line), mine, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // The marker names this exe folder.
    private static bool Marked(string markerName, string perUserFolder, string exeFolder) =>
        Marks(Path.Combine(perUserFolder, markerName), exeFolder);

    private static string Normal(string folder) => folder.Trim().TrimEnd('\\', '/');

    private static void Remember(string marker, string exeFolder)
    {
        try
        {
            if (Marks(marker, exeFolder)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
            if (!File.Exists(marker) || File.ReadLines(marker).FirstOrDefault() != MarkerHeader)
                File.WriteAllText(marker, MarkerHeader + "\n");
            File.AppendAllText(marker, Normal(exeFolder) + "\n");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Can't remember the choice: the next start decides again.
        }
    }

    /// <summary><c>%LOCALAPPDATA%</c> plus the app's technical folder name.</summary>
    internal static string PerUser(string title) => PerUser(title, RuntimeIdentity.Default);

    /// <inheritdoc cref="PerUser(string)"/>
    internal static string PerUser(string title, RuntimeIdentity identity)
    {
        var name = SafeName(TechnicalName(title, identity));
        if (name.Length == 0) name = SafeName(Path.GetFileNameWithoutExtension(Environment.ProcessPath));
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name.Length > 0 ? name : "app");
    }

    /// <summary>
    /// The name the per-user folder and share-code app id use. An explicit
    /// <see cref="RuntimeIdentity.LocalAppDataFolder"/> or <see cref="RuntimeIdentity.AppId"/> wins.
    /// A custom title is kept, so existing apps don't move. The neutral default title
    /// (<c>"Overlay"</c>) is not unique, so it becomes the exe name plus a short hash of
    /// the exe folder: two different apps with default titles no longer share settings.
    /// </summary>
    internal static string TechnicalName(string title, RuntimeIdentity identity) =>
        identity.LocalAppDataFolder ?? ShareName(title, identity);

    /// <summary>
    /// The name share codes use: the explicit <see cref="RuntimeIdentity.AppId"/>, a
    /// custom title, or the stable exe identity for the neutral default title. Unlike
    /// <see cref="TechnicalName"/>, a per-user folder override does not change codes.
    /// </summary>
    internal static string ShareName(string title, RuntimeIdentity identity)
    {
        if (identity.AppId is { } appId) return appId;
        var trimmed = title.Trim();
        if (trimmed.Length > 0 && !trimmed.Equals(LaniakeaOptions.DefaultTitle, StringComparison.OrdinalIgnoreCase))
            return trimmed;

        var exe = Path.GetFileNameWithoutExtension(Environment.ProcessPath);
        var folderName = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folderName + "|" + (exe ?? ""))))[..8];
        var name = SafeName(exe);
        return (name.Length > 0 ? name : "app") + "_" + hash;
    }

    private static string SafeName(string? name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string((name ?? "").Where(c => !invalid.Contains(c)).ToArray()).Trim().TrimEnd('.');
    }

    /// <summary>True when a file can be created in <paramref name="folder"/> (tried with a temporary file that deletes itself).</summary>
    internal static bool IsWritable(string folder) => IsWritable(folder, RuntimeIdentity.Default.WriteProbePrefix);

    /// <inheritdoc cref="IsWritable(string)"/>
    internal static bool IsWritable(string folder, string probePrefix)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var probe = Path.Combine(folder, $"{probePrefix}{Guid.NewGuid():N}.tmp");
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }
}
