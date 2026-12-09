namespace Laniakea;

// One root for the files an app writes, and where picked pictures live.
public sealed partial class LaniakeaOptions
{
    /// <summary>
    /// One folder for everything the app writes: settings, configs, themes,
    /// logs, the error log, markers and pictures. Null (the default): the
    /// current behaviour, next to the exe or in the per-user folder.
    /// <para>A relative path is placed next to the exe; an absolute path is
    /// used as given. With this set, Laniakea UI does not check or write the exe
    /// folder, so it is the choice for a menu that runs inside another
    /// program.</para>
    /// </summary>
    public string? DataDirectory { get; init; }

    /// <summary>
    /// Where picked pictures are copied. Null: <see cref="DataDirectory"/>,
    /// or next to the exe when that is null. A relative path is placed under
    /// <see cref="DataDirectory"/> (or next to the exe).
    /// </summary>
    public string? PictureFolder { get; init; }

    /// <summary>
    /// True (the default): a picked picture is copied and the settings store
    /// only its file name. False: the picked file's full path is stored and
    /// nothing is copied.
    /// </summary>
    public bool StorePickedPictures { get; init; } = true;

    /// <summary>The absolute data folder, or null when files follow the exe/per-user rule.</summary>
    internal string? DataDirectoryRoot => Root(DataDirectory, AppContext.BaseDirectory);

    /// <summary>The absolute picture folder (data folder, picture folder, or next to the exe).</summary>
    internal string PictureFolderRoot =>
        Root(PictureFolder, DataDirectoryRoot ?? AppContext.BaseDirectory) ?? DataDirectoryRoot ?? AppContext.BaseDirectory;

    /// <summary>Where an error goes when the normal log could not be written.</summary>
    internal string StorageFallbackFolder => DataDirectoryRoot ?? PerUserFolder();

    private static string? Root(string? path, string baseFolder)
    {
        if (path is null) return null;
        return Path.IsPathRooted(path)
            ? Path.GetFullPath(path)
            : Path.GetFullPath(Path.Combine(baseFolder, path));
    }
}
