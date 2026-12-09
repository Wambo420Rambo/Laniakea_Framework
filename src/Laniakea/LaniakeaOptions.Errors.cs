namespace Laniakea;

// What happens with an error that closes the menu.
public sealed partial class LaniakeaOptions
{
    /// <summary>
    /// Whether an error that closes the menu shows a message box. <see cref="Laniakea.ErrorDialog.Auto"/>
    /// (the default): yes when the menu runs as its own program, no with
    /// <see cref="LaniakeaApp{TSettings}.Attach"/>. The details always go to <c>error.log</c>
    /// and to <see cref="LaniakeaApp{TSettings}.ErrorReported"/>. The environment variable
    /// <c>APP_NO_DIALOGS=1</c> turns every message box off,
    /// whatever this says.
    /// </summary>
    public ErrorDialog ErrorDialog { get; init; } = ErrorDialog.Auto;

    /// <summary>Full path of the crash log: placed like <see cref="SettingsFile"/>.</summary>
    internal string ErrorLogPath() => Persistence.DataFolder.Resolve(ErrorLogFileName, Title, EffectiveIdentity, root: DataDirectoryRoot);
}
