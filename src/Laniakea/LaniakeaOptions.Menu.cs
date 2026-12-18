namespace Laniakea;

// The menu frame, the overlay extras and the app's process.
public sealed partial class LaniakeaOptions
{
    /// <summary>
    /// Which parts of Laniakea UI's menu frame show: the Exit app button, the X, search,
    /// undo, right-click reset and Laniakea UI's own notifications. All by default.
    /// <code>MenuParts = MenuParts.All &amp; ~(MenuParts.UnloadButton | MenuParts.Notices)</code>
    /// </summary>
    public MenuParts MenuParts { get; init; } = MenuParts.All;

    /// <summary>
    /// Enables general keyboard navigation of menu controls: Tab, arrows, page scrolling,
    /// and focused control activation. Off by default. Search, text entry, key capture,
    /// configured shortcuts and gamepad input are unchanged. This is the start value;
    /// set <c>menu.KeyboardNavigation</c> while the menu runs. With <c>Attach</c>, this
    /// controls Laniakea UI's own navigation shortcuts; the host owns ImGui's flags.
    /// </summary>
    public bool KeyboardNavigation { get; init; }

    /// <summary>
    /// Draws your own sidebar instead of Laniakea UI's, every frame the menu is open.
    /// The sidebar's background is already drawn, <see cref="Laniakea.Theme.SidebarWidth"/> wide;
    /// the top bar and the pages stay Laniakea UI's. Null (the default): the standard sidebar.
    /// If it throws, the error is reported and the standard sidebar shows until the menu
    /// is opened again. Set this or <see cref="DrawLayout"/>, not both.
    /// <code>DrawSidebar = shell => MySidebar.Draw(shell)</code>
    /// </summary>
    public Action<MenuShell>? DrawSidebar { get; init; }

    /// <summary>
    /// Draws the menu's whole frame: you decide where the navigation, the top bar and the
    /// open page go. Only the window's background and border are drawn for you, and the
    /// top edge (<see cref="Laniakea.Theme.DragStripHeight"/>) still drags the window.
    /// Null (the default): the standard layout, which also stands in when this throws.
    /// <code>DrawLayout = shell =>
    /// {
    ///     var (bar, page) = (shell.Area with { H = 56 }, shell.Area);
    ///     MyTabs.Draw(shell, bar);
    ///     shell.DrawPage(new Rect(page.X, bar.Bottom, page.W, page.H - bar.H));
    /// }</code>
    /// </summary>
    public Action<MenuShell>? DrawLayout { get; init; }

    /// <summary>
    /// Which cards the Theme page shows when <see cref="ThemePage"/> is on. All by
    /// default. A card left out keeps the values from these options.
    /// <code>ThemePage = true, ThemePageParts = ThemePageParts.Colours | ThemePageParts.Size</code>
    /// </summary>
    public ThemePageParts ThemePageParts { get; init; } = ThemePageParts.All;

    /// <summary>
    /// True (the default): notifications show. False: only errors show.
    /// A start value: with the Theme page's Overlay card, the user can change it.
    /// </summary>
    public bool Notifications { get; init; } = true;

    /// <summary>
    /// Where notifications show. Bottom right by default. A start value, like <see cref="Notifications"/>;
    /// <c>menu.NotificationCorner</c> changes it while the menu runs.
    /// </summary>
    public ScreenCorner NotificationCorner { get; init; } = ScreenCorner.BottomRight;

    /// <summary>How long each notification stays, in seconds (0.5 to 60). 3.5 by default. A start value, like <see cref="Notifications"/>.</summary>
    public float NotificationSeconds { get; init; } = 3.5f;

    /// <summary>
    /// Shows the watermark: a small bar with the title, FPS and time. Off by default.
    /// A start value: with the Theme page's Overlay card, the user can change it.
    /// </summary>
    public bool Watermark { get; init; }

    /// <summary>
    /// The menu's size in percent (50 to 200). 100 by default; the menu already grows
    /// with the screen's resolution. A start value: with the Theme page's Size card,
    /// the user picks between 80 and 150 %.
    /// </summary>
    public int UiScale { get; init; } = 100;

    /// <summary>
    /// True (the default): a second copy of the app from the same folder doesn't start
    /// (see <see cref="RuntimeIdentity.InstanceKey"/>). False: every copy starts. They
    /// then share the settings and config files, so give each copy its own
    /// <see cref="SettingsFile"/> or <see cref="DataDirectory"/>.
    /// </summary>
    public bool SingleInstance { get; init; } = true;

    /// <summary>
    /// False (the default): the overlay has no taskbar button and no Alt+Tab entry.
    /// True: it gets both, so users can find the app. Applies to Laniakea UI's own overlay;
    /// with <see cref="LaniakeaApp{TSettings}.Attach"/> your program owns its window.
    /// </summary>
    public bool ShowInTaskbar { get; init; }

    /// <summary>
    /// Experimental, false by default. True: Laniakea UI's own overlay draws through a
    /// flip-model swap chain that DirectComposition puts on the window, instead of the
    /// classic one: the compositor copies less each frame. Check on your machines that
    /// the overlay stays see-through and click-through before you ship with it.
    /// Ignored with <see cref="LaniakeaApp{TSettings}.Attach"/>.
    /// </summary>
    public bool FlipModelSwapChain { get; init; }

    /// <summary>
    /// The most frames a second Laniakea UI's own overlay draws: 120 by default. The
    /// overlay waits for the monitor's refresh too, so on a 60 Hz or 120 Hz screen this
    /// changes nothing; on a faster screen it keeps the overlay from taking GPU and CPU
    /// time from the game. 0: no cap beyond the monitor's refresh. Otherwise 15 to 1000.
    /// Ignored with <see cref="LaniakeaApp{TSettings}.Attach"/>, where your program draws.
    /// </summary>
    public int MaxFrameRate { get; init; } = 120;

    private void ValidateMenu()
    {
        if (DrawSidebar is not null && DrawLayout is not null)
            throw new InvalidOperationException(
                "LaniakeaOptions.DrawSidebar and DrawLayout are both set. A layout draws its own sidebar: keep one of them.");
        if ((MenuParts & ~MenuParts.All) != 0)
            throw new InvalidOperationException($"LaniakeaOptions.MenuParts has an unknown value: {MenuParts}.");
        if ((ThemePageParts & ~ThemePageParts.All) != 0)
            throw new InvalidOperationException($"LaniakeaOptions.ThemePageParts has an unknown value: {ThemePageParts}.");
        if (!Enum.IsDefined(NotificationCorner))
            throw new InvalidOperationException($"LaniakeaOptions.NotificationCorner has an unknown value: {NotificationCorner}.");
        if (!(NotificationSeconds is >= 0.5f and <= 60f))
            throw new InvalidOperationException($"LaniakeaOptions.NotificationSeconds must be between 0.5 and 60, not {NotificationSeconds}.");
        if (UiScale is < 50 or > 200)
            throw new InvalidOperationException($"LaniakeaOptions.UiScale must be between 50 and 200, not {UiScale}.");
        if (MaxFrameRate != 0 && MaxFrameRate is < 15 or > 1000)
            throw new InvalidOperationException($"LaniakeaOptions.MaxFrameRate must be 0 (no cap) or between 15 and 1000, not {MaxFrameRate}.");
    }

    /// <summary>The Theme page is on and shows at least one card.</summary>
    internal bool ShowsThemePage => ThemePage && ThemePageParts != ThemePageParts.None;

    internal bool Has(MenuParts part) => (MenuParts & part) == part;
}
