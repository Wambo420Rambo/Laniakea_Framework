using Laniakea.Host;
using Laniakea.Rendering;
using Laniakea.Theming;

namespace Laniakea.Builtin;

// The Theme page's choices into the live look.
internal sealed partial class MenuPages
{
    // ── Applying ────────────────────────────────────────────────────────

    private string? _lastPreset;
    private (string, System.Numerics.Vector4, float, float, int, Theme?)? _lastLook;

    /// <summary>Every theme the user can pick.</summary>
    public Theming.ThemeRegistry Themes { get; }

    /// <summary>The Theme page's list: Laniakea UI's presets, the app's themes, then theme files.</summary>
    public IReadOnlyList<string> ThemeNames => Themes.Names;

    /// <summary>Theme files are on (a themes folder is set): shows the editor and folder rows.</summary>
    public bool ThemeFilesOn => Themes.Folder is not null;

    /// <summary>Colours being changed in the editor, shown live until saved or thrown away.</summary>
    public Theme? EditedTheme { get; set; }

    /// <summary>The accent when the editor's first change was made: what "Undo changes" puts back.</summary>
    internal System.Numerics.Vector4 AccentBeforeEdit { get; set; }

    /// <summary>Opens the colour editor (set by the runtime, which owns the panels).</summary>
    public Action? OpenEditor { get; set; }

    /// <summary>Hides the colour editor.</summary>
    public Action? CloseEditor { get; set; }

    /// <summary>The theme the page has picked, before accent and opacity.</summary>
    public Theme Picked => Themes.Get(Preset) ?? _app;
    private readonly Rendering.TextCache<string?> _background = new(PictureFiles.Resolve!);

    /// <summary>
    /// The app changed its own theme (<c>menu.Theme</c>). It is the Default entry, so a user who
    /// picked another theme keeps that one, and an accent the user chose stays too.
    /// </summary>
    public void SetApp(Theme app)
    {
        var followsApp = string.Equals(Preset, "Default", StringComparison.OrdinalIgnoreCase)
            && Accent with { W = 1f } == _app.Accent with { W = 1f };
        _app = app;
        Themes.SetApp(app);
        if (followsApp) Accent = app.Accent;
    }

    /// <summary>Puts the Theme page's choices into <paramref name="skin"/>. Cheap when nothing changed; call every frame.</summary>
    public void Apply(Skin skin)
    {
        // Picking a preset brings its accent; the saved accent wins at start-up.
        Themes.Tick(Environment.TickCount64);
        if (_lastPreset is not null && Preset != _lastPreset)
        {
            Accent = Picked.Accent;
            EditedTheme = null;
        }
        _lastPreset = Preset;

        var look = (Preset, Accent, Opacity, SidebarOpacity, Themes.Version, EditedTheme);
        if (_lastLook is not { } last || last != look)
        {
            skin.Theme = ThemeLook.Compose(EditedTheme ?? Picked, Accent, Opacity, SidebarOpacity);
            _lastLook = look;
        }

        skin.Background = _background.Get(Background);
        skin.BackgroundStrength = BackgroundStrength;
        skin.BackgroundUnderSidebar = BackgroundSidebar;
        skin.Scale = Math.Clamp(Scale, 50, 200) / 100f;
        Host.Notifications.Enabled = Notifications;
        Host.Notifications.Corner = NotificationCorner;
        Host.Notifications.Seconds = Math.Clamp(NotificationSeconds, 0.5f, 60f);
        Host.Notifications.Scale = Math.Clamp(NotificationSize, 50, 300) / 100f;
    }
}
