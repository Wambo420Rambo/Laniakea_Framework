using System.Diagnostics;
using System.Numerics;
using Laniakea.Configs;
using Laniakea.Host;
using Laniakea.Model;
using Laniakea.Rendering;
using Laniakea.Theming;

namespace Laniakea.Builtin;

/// <summary>
/// Laniakea UI's own pages, built from attributes like any settings class and saved
/// in the settings file's "menu" section: Configs (saved configs, import and
/// export) and Theme (preset, accent, background picture, size, overlay extras).
/// </summary>
internal sealed partial class MenuPages
{
    public const string ConfigsPage = "Configs";
    public const string ThemePage = "Theme";

    private Theme _app;
    private readonly LaniakeaOptions _start; // the developer's start values for the Theme page's fields

    public MenuPages(ConfigStore configs, Theme app, ConfigSharing sharing, Theming.ThemeRegistry? themes = null, LaniakeaOptions? options = null)
    {
        _app = app;
        _start = options ?? new LaniakeaOptions();
        Themes = themes ?? new Theming.ThemeRegistry(app, null, null, _ => { });
        _sharing = sharing;
        Configs = new ConfigList(configs);
        Accent = app.Accent;
        StartValues();
    }

    // The fields the developer can preset in LaniakeaOptions; the user's saved choices load over them.
    private void StartValues()
    {
        Scale = _start.UiScale;
        Watermark = _start.Watermark;
        Notifications = _start.Notifications;
        NotificationCorner = _start.NotificationCorner;
        NotificationSeconds = _start.NotificationSeconds;
    }

    /// <summary>The Theme page with only the cards in <paramref name="parts"/>.</summary>
    public static Page ThemeCards(Page page, ThemePageParts parts)
    {
        if (parts == ThemePageParts.All) return page;
        var sections = page.Sections.Where(section => (parts & CardOf(section.Title)) != 0).ToList();
        return new Page(page.Name, page.Group, page.Icon, sections) { IconName = page.IconName, Custom = page.Custom };
    }

    private static ThemePageParts CardOf(string title) => title switch
    {
        "Colours" => ThemePageParts.Colours,
        "Background" => ThemePageParts.Background,
        "Size" => ThemePageParts.Size,
        "Overlay" => ThemePageParts.Overlay,
        _ => throw new InvalidOperationException($"The Theme page's card \"{title}\" has no ThemePageParts flag."),
    };

    // ── Configs ─────────────────────────────────────────────────────────

    [Page(ConfigsPage, Group = "Settings", Icon = Icon.Folder)]
    [Section("Saved configs", Icon = Icon.Folder)]
    [Configs] public ConfigList Configs;

    [Section("Share", Icon = Icon.Globe, Column = 1)]
    [Button("Copy code", Label = "Export", Description = "Copies your settings as one short code to share. Key binds stay out unless you include them.")]
    public void Export() => CopyConfigCode();

    [Toggle(Label = "Include key binds", Description = "Put your key binds in the code too.")]
    public bool ShareKeys;

    [Button("Paste code", Label = "Import", Description = "Reads a code from the clipboard and shows what it would change first.")]
    public void Import() => ReadConfigCode(Clipboard.GetText());

    [ImportPreview(Label = "Will change", ShowIf = nameof(ImportPending))]
    public string[] ImportSummary => _importSummary;

    [Button("Apply", Label = "Use this code", ShowIf = nameof(ImportPending))]
    public void ApplyImport() => ApplyConfigCode();

    [Button("Cancel", Label = "Don't use it", ShowIf = nameof(ImportPending))]
    public void CancelImport()
    {
        _pendingImport = null;
        _previewValues = [];
        _importSummary = [];
    }

    public bool ImportPending => _pendingImport is not null;

    [Separator]
    [Button("Open", Label = "Configs folder", Description = "Each config is a .json file in this folder.")]
    public void OpenFolder()
    {
        Directory.CreateDirectory(Configs.Store.Folder);
        Process.Start(new ProcessStartInfo { FileName = Configs.Store.Folder, UseShellExecute = true });
    }

    // ── Theme ───────────────────────────────────────────────────────────

    [Page(ThemePage, Group = "Settings", Icon = Icon.Palette)]
    [Section("Colours", Icon = Icon.Palette)]
    [Dropdown(ItemsFrom = nameof(ThemeNames), Label = "Theme",
        Description = "A ready-made look: a built-in preset, one of the app's own, or a file in the themes folder. Picking one also sets its accent colour.")]
    public string Preset = "Default";

    [Color(Label = "Accent")] public Vector4 Accent;

    [Slider(0.5f, 1f, Step = 0.05f, Format = "0%", Label = "Menu opacity",
        Description = "Below 100 % the game shows through the page area and its cards. Text stays solid.")]
    public float Opacity = 1f;

    [Slider(0.5f, 1f, Step = 0.05f, Format = "0%", Label = "Sidebar opacity",
        Description = "How solid the navigation's background is. Text and icons stay solid.")]
    public float SidebarOpacity = 1f;

    [Separator]
    [Button("Reset theme", Confirm = true)]
    public void ResetTheme()
    {
        Preset = "Default";
        EditedTheme = null;
        Accent = _app.Accent;
        Opacity = 1f;
        SidebarOpacity = 1f;
        Background = null;
        BackgroundStrength = 0.5f;
        WatermarkSize = 100;
        NotificationCorner = _start.NotificationCorner;
        NotificationSeconds = _start.NotificationSeconds;
        NotificationSize = 100;
        BackgroundSidebar = true;
        Scale = _start.UiScale;
    }

    [Button("Copy code", Label = "Share theme", Description = "Copies this look as a short code (the background picture stays out).")]
    public void CopyTheme() => CopyThemeCode();

    [Button("Paste code", Label = "Use a theme code", Description = "Takes a look someone shared with Share theme.")]
    public void PasteTheme() => PasteThemeCode();

    [Button("Edit", Label = "Edit colours", ShowIf = nameof(ThemeFilesOn),
        Description = "Change every colour live, then save it as a theme file.")]
    public void EditColours() => OpenEditor?.Invoke();

    [Button("Open", Label = "Themes folder", ShowIf = nameof(ThemeFilesOn), Description = "Theme files (.json) here show up in the list as soon as they are saved.")]
    public void OpenThemesFolder()
    {
        Directory.CreateDirectory(Themes.Folder!);
        Process.Start(new ProcessStartInfo { FileName = Themes.Folder, UseShellExecute = true });
    }

    [Section("Background", Icon = Icon.Picture)]
    [NotShared]
    [Picture(Label = "Picture", Description = "Shown behind the menu. PNG, JPG, BMP or GIF up to 16 MB.")]
    public string? Background;

    [Slider(0.1f, 1f, Step = 0.05f, Format = "0%", Label = "Picture strength", EnableIf = nameof(HasBackground))]
    public float BackgroundStrength = 0.5f;

    [Toggle(Label = "Behind sidebar", EnableIf = nameof(HasBackground),
        Description = "Show the picture behind the navigation too. Off keeps it to the page area.")]
    public bool BackgroundSidebar = true;

    public bool HasBackground => Background is not null;

    [Section("Size", Icon = Icon.Monitor, Column = 1)]
    [Slider(80, 150, Step = 10, Suffix = " %", Label = "UI scale", Description = "Makes the menu bigger or smaller. It already grows with your screen's resolution.")]
    public int Scale = 100;

    [Section("Overlay", Icon = Icon.Layers, Column = 1)]
    [Toggle(Label = "Watermark", Description = "A small bar in the top-left corner with the name, FPS and time.")]
    public bool Watermark;

    [Slider(70, 200, Step = 10, Suffix = " %", Label = "Watermark size", EnableIf = nameof(Watermark))]
    public int WatermarkSize = 100;

    [Toggle(Label = "Frame times", EnableIf = nameof(Watermark),
        Description = "Adds how long the menu (menu) and your own drawing (draw) take each frame, in milliseconds.")]
    public bool FrameTimes;

    [Separator]
    [Toggle(Label = "Notifications", Description = "Short messages in a corner of the screen (errors always show).")]
    public bool Notifications = true;

    [Dropdown(Label = "Position", Description = "Custom: drag the box that shows while the menu is open.")]
    public ScreenCorner NotificationCorner = ScreenCorner.BottomRight;

    [Slider(1, 10, Step = 0.5f, Suffix = " s", Label = "Duration")]
    public float NotificationSeconds = 3.5f;

    [Slider(70, 200, Step = 10, Suffix = " %", Label = "Notification size")]
    public int NotificationSize = 100;

    [Button("Show a test notification")]
    public void TestNotification() => Host.Notifications.Show("This is a notification");
}
