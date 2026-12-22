using System.Collections.Concurrent;
using Laniakea.Builtin;
using Laniakea.Host;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea;

/// <summary>
/// A menu you control from your own code. Make one with
/// <see cref="LaniakeaMenu.Create{TSettings}"/>, subscribe to its events, then
/// <see cref="Start"/> it. <see cref="LaniakeaMenu.Run{TSettings}"/> is the
/// one-line version.
/// <code>using var menu = LaniakeaMenu.Create(settings, options);
/// menu.Loaded  += () => StartMyWork(settings);
/// menu.Changed += change => Log(change.Name, change.NewValue, change.Reason);
/// menu.Start();                // returns at once; the menu runs on its own thread
/// menu.Set(s => s.Fov = 60);   // safe from any thread: applied between frames, kept in range, saved
/// var copy = menu.Snapshot();  // one consistent copy of every setting
/// menu.Closed.Wait();</code>
/// </summary>
/// <remarks>
/// <see cref="Changed"/>, <see cref="Shown"/> and <see cref="Hidden"/> are
/// raised on the menu's render thread (on the thread that calls
/// <see cref="Start"/> for <see cref="ChangeReason.Load"/>): keep handlers
/// quick and hand longer work to your own thread. An exception in a handler
/// is logged (with its stack trace, in <see cref="Log"/> and <c>error.log</c>),
/// shown as a red notification, and the menu carries on.
/// </remarks>
public sealed partial class LaniakeaApp<TSettings> : IDisposable where TSettings : class
{
    private readonly LaniakeaOptions _options;
    private readonly SettingsFile _file;
    private readonly Func<string?> _settleFiles;
    private readonly AppLifecycle _life;
    private readonly ErrorSink _errors;
    private volatile MenuRuntime? _runtime;
    private volatile ILaniakeaBackend? _backend;

    internal LaniakeaApp(TSettings settings, LaniakeaOptions options, MenuSetup setup, Func<string?>? settleFiles = null)
    {
        Settings = settings;
        _options = options;
        _settleFiles = settleFiles ?? options.SettleFiles;
        _life = new AppLifecycle(this, options.Title, options.EffectiveIdentity, options.SingleInstance);
        _errors = new ErrorSink(options.Title, options.ErrorLogPath, options.ErrorDialog,
            options.StorageFallbackFolder, options.DialogsVariable);
        setup.Context.Faults.Errors = _errors;
        Setup = setup;
        _theme = options.Theme;
        _file = new SettingsFile(setup.Model, options.SettingsPath(), setup.CreateDefaults, setup.Changes,
            AppContext.TryGetSwitch("Laniakea.KeepSettingsBackup", out var backup) && backup
                ? new BackgroundWriter { KeepPrevious = true } : null)
        {
            Version = options.SettingsVersion,
            Migrate = options.OnMigrate,
            DataDirectoryRoot = options.DataDirectoryRoot,
        };
        Config = new ConfigCodes(setup.Sharing, OnMenuThread);
        Pages = new PageList(setup.Model, OnMenuThreadState);
        Log = new LaniakeaLog(options.LogSize, options.LogPath());
        _file.Values.Unreadable = Log.RecordUnreadableValue;
        _file.LeftOut = Log.RecordLeftOutValue;
        // Errors in your handlers, OnDraw, panels and controls are reported, logged and survived (Host/Faults.cs).
        setup.Changes.Fault = (where, error) => Faults.Report(setup.Context.Faults, where, error);
        setup.Context.Faults.Logged = (where, error) => Log.Error(where + " failed", error);
        setup.Context.Faults.Warned = Log.Warn;
        if (options.LogPage)
            Pages.Add(Builtin.LogPage.Name, new Builtin.LogPage(Log, _file, () => _runtime, () => _bridge).Draw, Icon.Layers, "Settings");
        TakeFirstSnapshot();
    }

    /// <summary>Pages made from code: add and remove them at any time.</summary>
    public PageList Pages { get; }

    /// <summary>The app's log: Info, Warn and Error lines, kept in memory, on the Log page and in a file if asked (see <see cref="LaniakeaOptions.LogPage"/>).</summary>
    public LaniakeaLog Log { get; }

    /// <summary>Panels on the overlay (HUDs): add and remove them at any time.</summary>
    public PanelList Panels => _file.Panels;

    /// <summary>Config codes: the same short codes as the Configs page's Export and Import.</summary>
    public ConfigCodes Config { get; }

    /// <summary>The settings object the menu edits.</summary>
    /// <remarks>
    /// The menu changes it on its own thread (the render thread, or yours with <c>Attach</c>).
    /// Read and write it there, or inside <c>Set</c> and <c>OnChange</c>. From any other thread,
    /// reading or writing its members races the menu: use <see cref="Snapshot"/> for related
    /// values, a <c>menu.Setting(s =&gt; s.X)</c>
    /// handle for one value, and <c>Set</c> to change it.
    /// </remarks>
    public TSettings Settings { get; }

    /// <summary>The built menu, for tests.</summary>
    internal MenuSetup Setup { get; }

    /// <summary>The settings file, for tests.</summary>
    internal SettingsFile SettingsStore => _file;

    /// <summary>The running menu, or null before Start/Attach and after it closed. For tests.</summary>
    internal MenuRuntime? Runtime => _runtime;

    /// <summary>Start-to-close state, for tests.</summary>
    internal AppLifecycle Lifecycle => _life;

    /// <summary>Raised for every setting that changes, whatever changed it.</summary>
    public event Action<SettingChange>? Changed
    {
        add => Setup.Changes.Changed += value;
        remove => Setup.Changes.Changed -= value;
    }

    /// <summary>Raised once in <see cref="Start"/>, after the settings file was read (or there was none).</summary>
    public event Action? Loaded;

    /// <summary>
    /// Raised on the menu's thread at the start of every frame, before the menu
    /// draws: the place for per-frame work that must not race the menu. Keep it quick.
    /// </summary>
    public event Action? Frame;

    /// <summary>
    /// Raised once on the menu's thread when it is closing (Exit app, panic key,
    /// <see cref="Stop"/> or an error), before the settings are saved and
    /// <see cref="LaniakeaOptions.OnClose"/> runs. A last <see cref="Set"/> here is saved.
    /// </summary>
    public event Action? Closing;

    /// <summary>Raised when the menu opens (menu key or <see cref="Visible"/>).</summary>
    public event Action? Shown;

    /// <summary>Raised when the menu closes (menu key, X or <see cref="Visible"/>). The overlay keeps running.</summary>
    public event Action? Hidden;

    /// <summary>Counts setting changes. While running with snapshot support, advances when the frame publishes its snapshot.</summary>
    public long Version => IsRunning && CanSnapshot ? Setup.Changes.PublishedVersion : Setup.Changes.Version;

    /// <summary>True between <see cref="Start"/> and the menu closing.</summary>
    public bool IsRunning => _life.IsRunning;

    /// <summary>Completes when the menu has closed (Exit app, panic key, <see cref="Stop"/> or an error), after the final save attempt for a running menu and a bounded wait for sound shutdown. Write failures are logged.</summary>
    public Task Closed => _life.Completion;

    /// <summary>The error that closed the menu, a final settings-save failure, or null.</summary>
    public Exception? Error { get; private set; }

    /// <summary>Whether the menu is showing. Setting it opens or closes the menu (from any thread).</summary>
    public bool Visible
    {
        get => _runtime?.MenuVisible ?? !_options.StartHidden;
        set => Post(runtime =>
        {
            if (value) runtime.Menu.Show();
            else runtime.Menu.Hide();
        });
    }

    /// <summary>Opens the menu on <paramref name="page"/> (and <paramref name="tab"/>, if the page has tabs). From any thread.</summary>
    public void ShowPage(string page, string? tab = null)
    {
        var found = Setup.Model.Pages.FirstOrDefault(p => p.Name.Equals(page, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"There is no page called \"{page}\".", nameof(page));
        var tabName = tab is null ? null : ResolveTab(found, tab);
        Post(runtime =>
        {
            runtime.Menu.ShowPage(found, tabName);
            runtime.Menu.Show();
        });
    }

    internal static string ResolveTab(Page page, string tab)
    {
        foreach (var name in page.Tabs)
            if (name.Equals(tab, StringComparison.Ordinal)) return name;

        string? match = null;
        foreach (var name in page.Tabs)
        {
            if (!name.Equals(tab, StringComparison.OrdinalIgnoreCase)) continue;
            if (match is not null)
                throw new ArgumentException($"Tab \"{tab}\" is ambiguous on {page.Name}: \"{match}\" and \"{name}\". Use the tab's exact capitalization.", nameof(tab));
            match = name;
        }

        return match ?? throw new ArgumentException($"The {page.Name} page has no tab called \"{tab}\".", nameof(tab));
    }

    private void RaiseFrame() => RaiseEach("Frame handler", Frame);
}
