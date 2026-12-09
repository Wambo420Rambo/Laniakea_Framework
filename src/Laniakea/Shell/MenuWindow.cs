using System.Numerics;
using ImGuiNET;
using Laniakea.Host;
using Laniakea.Input;
using Laniakea.Layout;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Shell;

/// <summary>
/// The menu window: a fixed-size, draggable frame holding the sidebar, the
/// top bar and the current page.
/// </summary>
internal sealed partial class MenuWindow
{
    private const ImGuiWindowFlags Flags =
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
        ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse |
        ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoCollapse |
        ImGuiWindowFlags.NoBackground;

    private readonly Skin _skin;
    private readonly bool _liveScale;
    private readonly Interaction _interaction;
    private readonly Sidebar _sidebar;
    private readonly TopBar _topBar;
    private readonly PageView _pageView;
    private readonly ResizeGrip _grip;
    private readonly SettingsFile _file;

    private Theme _theme => _skin.Theme;

    private Page _page;
    private readonly Dictionary<string, string?> _tabs = []; // the tab picked on each page
    private Vector2? _position; // null until the first frame centres the window
    private float _mouseScale = 1f; // the scale when the mouse button went down

    public MenuWindow(MenuModel model, LaniakeaOptions options, Interaction interaction, SettingsFile file, Skin skin, Func<float>? dpiScale = null)
    {
        (_skin, _dpiScale) = (skin, dpiScale ?? (() => 1f));
        Visible = !options.StartHidden;
        _liveScale = options.LiveScale;
        _interaction = interaction;
        _sidebar = new Sidebar(model, options, interaction, skin);
        _topBar = new TopBar(skin, options.Has(MenuParts.CloseButton));
        _pageView = new PageView(skin, interaction, file);
        _grip = new ResizeGrip(skin);
        _file = file;
        _position = file.WindowPosition;
        _model = model;
        _page = model.Pages[0];
    }

    private readonly MenuModel _model;

    // The open page was a code page that was removed: back to the first page.
    private void KeepPageValid()
    {
        var pages = _model.Pages;
        for (var i = 0; i < pages.Count; i++)
            if (ReferenceEquals(pages[i], _page)) return;
        _page = pages[0];
    }

    private volatile bool _visible = true;

    /// <summary>Whether the menu is showing. Written on the render thread, read from other threads through the app.</summary>
    public bool Visible { get => _visible; private set => _visible = value; }

    /// <summary>Where the menu was drawn last frame, in screen pixels.</summary>
    internal Rect ScreenBounds { get; private set; }

    /// <summary>The UI scale the menu is drawn at (the host bakes the fonts at it).</summary>
    public float Scale { get; private set; } = 1f;

    /// <summary>Switches to <paramref name="page"/> and, if given, its <paramref name="tab"/> (for tests; users switch in the sidebar).</summary>
    internal void ShowPage(Page page, string? tab = null)
    {
        _page = page;
        if (tab is not null) _tabs[page.Name] = tab;
    }

    /// <summary>Set when the user confirmed Unload. The host closes the app.</summary>
    public bool UnloadRequested { get; private set; }

    public void Show() => Visible = true;

    public void Toggle()
    {
        if (Visible) Hide();
        else Visible = true;
    }

    /// <summary>Hides the menu; an open popup closes and key capture stops.</summary>
    public void Hide()
    {
        Visible = false;
        _sidebar.Unload.Disarm();
        _sidebar.ClearSearch(); // reopen on the page list, not a stale search
        _interaction.Reset();
    }

    public void Draw()
    {
        // The picture dialog sits under the always-on-top overlay, so the menu steps aside while it is open.
        if (!Visible || PictureDialog.IsOpen) return;
        KeepPageValid();

        // Laid out at 100 %; UiScale makes it bigger or smaller on screen.
        var display = ImGui.GetIO().DisplaySize;
        var scale = Scale = NextScale(ThemeSize, display);
        var size = WindowSize(_file.WindowSize ?? ThemeSize, display, scale);
        var position = ClampToScreen(_position ?? (display - size * scale) * 0.5f, size * scale, display);
        var window = new Rect(position.X, position.Y, size.X, size.Y);
        ScreenBounds = new Rect(position.X, position.Y, size.X * scale, size.Y * scale);

        UiScale.Begin(position, scale, _mouseScale);
        try
        {
            DrawWindow(window, display);
        }
        finally
        {
            UiScale.End();
        }
    }

    private void DrawWindow(Rect window, Vector2 display)
    {
        var cover = UiScale.Cover(window);
        ImGui.SetNextWindowPos(cover.Min, ImGuiCond.Always);
        ImGui.SetNextWindowSize(cover.Size, ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 0f);

        ImGui.Begin("##menu", Flags);
        UiScale.Track(ImGui.GetWindowDrawList());
        var p = new Painter(ImGui.GetWindowDrawList());
        p.PushClip(window);
        var closeClicked = false;
        // Whatever a section throws, the ImGui window stack, style vars and clip are balanced again:
        // an unbalanced stack corrupts the context and would break the error message and the log too.
        try
        {
            var (position, dragFinished) = HandleDrag(window, display);
            _position = position;
            if (dragFinished)
            {
                _file.WindowPosition = position;
                _file.MarkChanged(Environment.TickCount64);
            }

            // Behind the pages only: the sidebar has its own colour and opacity.
            p.Fill(PagesArea(window), _theme.Base, _theme.WindowRadius, Corners.Right);
            if (DrawBackground(p, window))
            {
                // Keeps the breadcrumb and page title readable on a busy picture.
                var pages = PagesArea(window);
                p.Fill(pages with { H = _theme.TopBarHeight }, _theme.Surface, _theme.WindowRadius, Corners.TopRight);
            }
            if (_sidebar.Draw(p, window, ref _page, out var jump))
                UnloadRequested = true;
            if (jump is not null)
            {
                _page = jump.Page;
                if (jump.Section is { } section)
                {
                    if (section.Tab is { } jumpTab) _tabs[_page.Name] = jumpTab;
                    section.Collapsed = false;
                    if (jump.Row?.Parent is { } parent) parent.Expanded = true;
                    _pageView.Reveal(section, jump.Row);
                }
            }
            var tab = _tabs.GetValueOrDefault(_page.Name);
            _pageView.Draw(p, window, _page, tab);
            p.Border(window, _theme.Line, _theme.WindowRadius);
            Resize(p, window, display);

            // Last, so the X still works while a popup is open.
            closeClicked = _topBar.Draw(p, window, _page, ref tab, _interaction.PopupOpen);
            _tabs[_page.Name] = tab;
        }
        finally
        {
            p.PopClip();
            ImGui.End();
            ImGui.PopStyleVar(3);
        }

        if (closeClicked) Hide();
    }

}
