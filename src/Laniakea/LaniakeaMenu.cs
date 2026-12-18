using Laniakea.Builtin;
using Laniakea.Host;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea;

/// <summary>The entry point: one call opens the overlay menu for a settings object.</summary>
public static class LaniakeaMenu
{
    /// <summary>
    /// The one-line version of <see cref="Create{TSettings}"/>: builds the menu,
    /// opens the overlay and waits until it is closed (Exit app button, panic key
    /// or an error). The final settings save has been attempted and
    /// <see cref="LaniakeaOptions.OnClose"/> has run when it returns. Returns 0, or 1 after an error: return it from <c>Main</c>.
    /// </summary>
    /// <remarks>
    /// <para>Start your own work (on another thread) <b>before</b> calling it,
    /// and stop it in <see cref="LaniakeaOptions.OnClose"/>. For events, writes from
    /// code or snapshots, use <see cref="Create{TSettings}"/>; Run is exactly
    /// <c>Create</c>, then <see cref="LaniakeaApp{TSettings}.Run"/>.</para>
    /// <para>The menu writes the settings object on its own render thread.
    /// Reading <c>bool</c>, <c>int</c>, <c>float</c>, enum and <see cref="Key"/>
    /// fields from other threads does not tear, but separate reads do not give
    /// a consistent group of values. Larger values such as a <c>Vector4</c> colour
    /// can tear even when copied into a local. Use <see cref="Create{TSettings}"/>
    /// and <see cref="LaniakeaApp{TSettings}.Snapshot"/> for a consistent read of
    /// menu settings. Treat the returned snapshot as read-only.</para>
    /// <para>Mistakes in the settings class or options show a message box that
    /// names the member (details go to <c>error.log</c> next to the exe) and return 1.</para>
    /// </remarks>
    public static int Run<TSettings>(TSettings settings, LaniakeaOptions? options = null)
        where TSettings : class
    {
        ArgumentNullException.ThrowIfNull(settings);
        options ??= new LaniakeaOptions();
        try
        {
            using var app = Create(settings, options);
            app.Run();
            return app.Error is null ? 0 : 1;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Any setup failure (bad settings class, a throwing control constructor, bad options) is fatal, named and returns 1.
            ErrorReport.SetupProblem(options, error);
            RunOnClose(options);
            return 1;
        }
    }

    /// <summary>
    /// Builds the menu for <paramref name="settings"/> without opening it.
    /// Subscribe to its events, then call <see cref="LaniakeaApp{TSettings}.Start"/>
    /// (returns at once), <see cref="LaniakeaApp{TSettings}.Run"/> (waits) or
    /// <see cref="LaniakeaApp{TSettings}.Attach"/> (your own ImGui program).
    /// </summary>
    /// <exception cref="InvalidOperationException">A mistake in the settings class (the message names the member) or in <paramref name="options"/>.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> or <see cref="LaniakeaOptions.Theme"/> is null.</exception>
    public static LaniakeaApp<TSettings> Create<TSettings>(TSettings settings, LaniakeaOptions? options = null)
        where TSettings : class
    {
        ArgumentNullException.ThrowIfNull(settings);
        options ??= new LaniakeaOptions();
        options.Validate();
        return new LaniakeaApp<TSettings>(settings, options, MenuSetup.Build(settings, options));
    }

    private static void RunOnClose(LaniakeaOptions options)
    {
        try
        {
            options.OnClose?.Invoke();
        }
        catch (Exception error)
        {
            ErrorReport.Crash(options, error);
        }
    }

    /// <summary>
    /// Shows a short message in a corner of the screen for a few seconds
    /// ("Config saved"). Safe to call from any thread, before or while the
    /// menu runs. The Theme page sets the corner, time and size, and can turn
    /// them off (errors still show).
    /// </summary>
    public static void Notify(string message, NoticeKind kind = NoticeKind.Info) => Notifications.Show(message, kind);
}
