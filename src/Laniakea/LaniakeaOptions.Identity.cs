using Laniakea.Configs;

namespace Laniakea;

// The technical identity, and the paths and names derived from it.
public sealed partial class LaniakeaOptions
{
    /// <summary>
    /// Technical names an app leaves on the machine: window class, mutex,
    /// bridge pipe, marker files and the per-user folder. <see cref="Title"/>
    /// stays the name people see. Set this before the menu is created.
    /// </summary>
    public RuntimeIdentity Identity { get; init; } = new();

    // Null: the identity's default name. A set value wins (the public property keeps its shape).
    private string? _settingsFile;

    internal RuntimeIdentity EffectiveIdentity => Identity ?? RuntimeIdentity.Default;

    /// <summary>
    /// The stable id share codes are tied to: the identity's, or one from the technical
    /// name (a custom title stays; the neutral default title adds the exe identity).
    /// </summary>
    internal string AppId => Identity?.AppId
        ?? ShareCode.AppId(Persistence.DataFolder.ShareName(Title, EffectiveIdentity));

    /// <summary>The per-user folder: the identity's name, or one made from the app id/title.</summary>
    internal string PerUserFolder() => Persistence.DataFolder.PerUser(Title, EffectiveIdentity);

    /// <summary>The crash log's file name.</summary>
    internal string ErrorLogFileName => EffectiveIdentity.ErrorLogFileName;

    /// <summary>The environment variable that turns message boxes off.</summary>
    internal string DialogsVariable => EffectiveIdentity.DialogsEnvironmentVariable;

    /// <summary>Full path of the configs folder (next to the exe, or the per-user folder when that isn't writable).</summary>
    internal string ConfigsPath() => Persistence.DataFolder.Locate(ConfigsFolder, Title, EffectiveIdentity, DataDirectoryRoot);

    /// <summary>Full path of the log file, or null (next to the exe, or the per-user folder when that isn't writable).</summary>
    internal string? LogPath() => LogFile is null ? null : Persistence.DataFolder.Locate(LogFile, Title, EffectiveIdentity, DataDirectoryRoot);

    /// <summary>Full path of the themes folder, or null when theme files are off.</summary>
    internal string? ThemesPath() => ThemesFolder is null ? null : Persistence.DataFolder.Locate(ThemesFolder, Title, EffectiveIdentity, DataDirectoryRoot);

    /// <summary>Full path of the settings file, or null when auto-save is off (next to the exe, or the per-user folder when that isn't writable).</summary>
    internal string? SettingsPath() => AutoSave ? Persistence.DataFolder.Locate(SettingsFile, Title, EffectiveIdentity, DataDirectoryRoot) : null;

    /// <summary>
    /// When the app starts: the per-user folder's marker, and the files from next to
    /// the exe copied there once. Building the app (<c>Create</c>) only works out the paths.
    /// </summary>
    internal void SettleFiles()
    {
        if (DataDirectoryRoot is null)
        {
            var requiredLegacySettings = AutoSave && !Path.IsPathRooted(SettingsFile) &&
                string.Equals(SettingsPath(), Path.Combine(PerUserFolder(), SettingsFile), StringComparison.OrdinalIgnoreCase)
                ? SettingsFile : null;
            Persistence.DataFolder.MigratePerUser(Title, EffectiveIdentity, requiredLegacySettings);
        }
        if (AutoSave)
        {
            Persistence.DataFolder.Resolve(SettingsFile, Title, EffectiveIdentity, root: DataDirectoryRoot, requireComplete: true);
        }
        if (ConfigsPage) Persistence.DataFolder.Resolve(ConfigsFolder, Title, EffectiveIdentity, root: DataDirectoryRoot);
        if (LogFile is not null) Persistence.DataFolder.Resolve(LogFile, Title, EffectiveIdentity, root: DataDirectoryRoot);
        if (ThemesFolder is not null) Persistence.DataFolder.Resolve(ThemesFolder, Title, EffectiveIdentity, shipped: true, root: DataDirectoryRoot);
    }
}
