namespace Laniakea;

/// <summary>
/// The technical names a Laniakea UI app leaves on the machine: window class, mutex,
/// pipe, marker files and the per-user folder. They are separate from
/// <see cref="LaniakeaOptions.Title"/>, which is the name people see.
/// <para>A default app uses neutral names (<c>local.app</c>, <c>.app-data</c>,
/// <c>settings.json</c>) and needs no configuration. Set values here when two
/// apps must not share a name, or when an app has to keep the names an older
/// version used. Values are fixed once the app is built: set them on the
/// options before <see cref="LaniakeaMenu.Create{TSettings}"/>.</para>
/// </summary>
public sealed class RuntimeIdentity
{
    /// <summary>
    /// Stable app id used in share codes and, when set, as the per-user folder
    /// name: 1-32 letters or digits. Null: derived from <see cref="LaniakeaOptions.Title"/>,
    /// or from the exe when the title is the neutral default <c>"Overlay"</c>.
    /// </summary>
    public string? AppId { get; init; }

    /// <summary>Stable key for the one-copy-per-app lock. Null: the app id, else the title (plus the exe folder).</summary>
    public string? InstanceKey { get; init; }

    /// <summary>Prefix of the overlay window's class. Null: <c>wnd</c> plus a random id.</summary>
    public string? WindowClassPrefix { get; init; }

    /// <summary>Prefix of the one-copy-per-app mutex. Must stay the same across runs.</summary>
    public string MutexPrefix { get; init; } = "local.app";

    /// <summary>
    /// Prefix both sides of a bridge pipe must agree on. Null: <c>Laniakea.Bridge</c>,
    /// the name older game plugins already use. A neutral prefix is opt-in and
    /// has to be passed to <c>LaniakeaLink.Connect(name, pipePrefix)</c> too.
    /// </summary>
    public string? PipePrefix { get; init; }

    /// <summary>The settings file's default name. <see cref="LaniakeaOptions.SettingsFile"/> overrides it.</summary>
    public string SettingsFileName { get; init; } = "settings.json";

    /// <summary>Name of the crash log written next to the settings file.</summary>
    public string ErrorLogFileName { get; init; } = "error.log";

    /// <summary>Marker that keeps the per-user folder in use once it was chosen.</summary>
    public string DataMarkerName { get; init; } = ".app-data";

    /// <summary>Manifest of the files copied from the exe folder to the per-user folder.</summary>
    public string ShippedManifestName { get; init; } = ".app-shipped";

    /// <summary>Prefix of pictures copied next to the exe (<c>app-avatar.png</c>).</summary>
    public string PicturePrefix { get; init; } = "app";

    /// <summary>Prefix of the temporary file that checks whether a folder is writable.</summary>
    public string WriteProbePrefix { get; init; } = ".app-write-";

    /// <summary>
    /// The per-user folder name under <c>%LOCALAPPDATA%</c>. Null: the app id,
    /// the title, or the exe identity for the neutral default title.
    /// </summary>
    public string? LocalAppDataFolder { get; init; }

    /// <summary>Environment variable that turns message boxes off when it is <c>1</c>.</summary>
    public string DialogsEnvironmentVariable { get; init; } = "APP_NO_DIALOGS";

    // The defaults, for code paths that carry no options (tests and helpers).
    internal static readonly RuntimeIdentity Default = new();

    /// <summary>Throws when a name can't work; called by <see cref="LaniakeaOptions.Validate"/>.</summary>
    internal void Validate()
    {
        RequireName(MutexPrefix, nameof(MutexPrefix));
        RequireName(SettingsFileName, nameof(SettingsFileName));
        RequireName(ErrorLogFileName, nameof(ErrorLogFileName));
        RequireName(DataMarkerName, nameof(DataMarkerName));
        RequireName(ShippedManifestName, nameof(ShippedManifestName));
        RequireName(PicturePrefix, nameof(PicturePrefix));
        RequireName(WriteProbePrefix, nameof(WriteProbePrefix));
        RequireName(DialogsEnvironmentVariable, nameof(DialogsEnvironmentVariable));
        OptionalName(AppId, nameof(AppId));
        if (AppId is { } appId && (appId.Length > 32 || !appId.All(char.IsLetterOrDigit)))
            throw new InvalidOperationException(
                $"RuntimeIdentity.AppId must be 1-32 letters or digits (it sits between dashes in a share code): \"{appId}\".");
        OptionalName(InstanceKey, nameof(InstanceKey));
        OptionalName(WindowClassPrefix, nameof(WindowClassPrefix));
        OptionalName(PipePrefix, nameof(PipePrefix));
        OptionalName(LocalAppDataFolder, nameof(LocalAppDataFolder));
        if (LocalAppDataFolder is { } folder && (Path.IsPathRooted(folder) || folder is "." or ".."))
            throw new InvalidOperationException($"RuntimeIdentity.LocalAppDataFolder must be one folder name, not \"{folder}\".");
    }

    private static void OptionalName(string? value, string name)
    {
        if (value is not null) RequireName(value, name);
    }

    private static void RequireName(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"RuntimeIdentity.{name} can't be empty.");
        if (value.IndexOfAny(['/', '\\', '\0']) >= 0)
            throw new InvalidOperationException($"RuntimeIdentity.{name} can't contain a path separator: \"{value}\".");
        if (value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidOperationException($"RuntimeIdentity.{name} contains a character a file name can't have: \"{value}\".");
    }
}
