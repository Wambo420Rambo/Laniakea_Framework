using System.Numerics;
using ImGuiNET;
using Laniakea.Host;
using Laniakea.Input;
using Laniakea.Layout;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Shell;

// Window size, dragging and scale.
internal sealed partial class MenuWindow
{
    /// <summary>The tab open on the current page, or null (for tests).</summary>
    internal string? CurrentTab => _tabs.GetValueOrDefault(_page.Name);

    /// <summary>Each tab's name and screen rectangle from the last draw (for tests).</summary>
    internal IReadOnlyList<(string Name, Rect Bounds)> TabRects => _topBar.LastTabs;

    private Vector2 ThemeSize => new(_theme.WindowWidth, _theme.WindowHeight);

    // The Theme page's picture, cropped to fill the window (or only the page area), under everything else.
    private bool DrawBackground(Painter p, Rect window)
    {
        if (_skin.Background is not { } picture || !Textures.TryGet(picture, out var texture, out var size)) return false;
        if (_skin.BackgroundUnderSidebar || UsesLayout) // your own layout has no sidebar to leave out
            p.Image(window, texture, size, _theme.WindowRadius, _skin.BackgroundStrength);
        else
            p.Image(PagesArea(window), texture, size, _theme.WindowRadius, _skin.BackgroundStrength, Corners.Right);
        return true;
    }

    private void Resize(Painter p, Rect window, Vector2 display)
    {
        var size = _grip.Update(p, window, enabled: !_interaction.PopupOpen);
        if (_grip.ResetRequested) _file.WindowSize = null;
        else if (size != window.Size) _file.WindowSize = WindowSize(size, display, UiScale.Value);
        if (_grip.Finished) _file.MarkChanged(Environment.TickCount64);
    }

    /// <summary>
    /// Keeps a dragged size usable: never narrower than the theme's width,
    /// which its cards are laid out for (the UI scale makes the whole menu
    /// smaller), and a few rows tall (taller pages scroll); at most the screen.
    /// </summary>
    private Vector2 WindowSize(Vector2 wanted, Vector2 display, float scale)
    {
        var t = _theme;
        // Never narrower than the sidebar plus a usable page area, so a theme with a tiny WindowWidth
        // can't make the page columns negative. Height stays as before (short pages scroll).
        var minWidth = MathF.Max(t.WindowWidth, t.SidebarWidth + t.WorkspacePaddingX * 2f + t.LeftColumnWidth + t.ColumnGap + 80f);
        var min = new Vector2(minWidth, MathF.Min(t.WindowHeight, t.TopBarHeight + 360f));
        var max = Vector2.Max(min, display / MathF.Max(scale, 0.01f));
        return Vector2.Round(Vector2.Clamp(wanted, min, max));
    }

    private Rect PagesArea(Rect window) =>
        new(window.X + _theme.SidebarWidth, window.Y, window.W - _theme.SidebarWidth, window.H);

    private bool _dragging;

    /// <summary>Dragging the strip along the top edge moves the window. True on the frame the drag ends.</summary>
    private (Vector2 Position, bool Finished) HandleDrag(Rect window, Vector2 display)
    {
        // Your own layout may have no X there: the whole top edge drags, and what you draw on it is clicked first.
        var right = UsesLayout ? window.Right : _topBar.CloseButton(PagesArea(window)).X - _theme.ItemInset;
        var strip = new Rect(window.X, window.Y, right - window.X, _theme.DragStripHeight);

        // A window too narrow for a strip leaves no drag area; ImGui asserts on a zero- or negative-size button.
        if (strip.W < 1f || strip.H < 1f)
        {
            _dragging = false;
            return (window.Min, false);
        }

        ImGui.SetCursorScreenPos(strip.Min);
        // The tab buttons sit on top of this strip and are submitted after it; without this they
        // never get hover (the strip would claim it) and a click on a tab would start a window drag.
        ImGui.SetNextItemAllowOverlap();
        ImGui.InvisibleButton("##drag", strip.Size);
        var held = ImGui.IsItemActive() && !_interaction.PopupOpen;
        if (held || (ImGui.IsItemHovered() && !_interaction.PopupOpen))
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeAll);

        var position = window.Min;
        if (held && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            position += UiScale.RealMouseDelta;

        var finished = _dragging && !held;
        _dragging = held;
        return (ClampToScreen(position, window.Size * UiScale.Value, display), finished);
    }

    /// <summary>
    /// The Theme page's scale, never bigger than the screen. By default it
    /// snaps in once no mouse button is down. With <see cref="LaniakeaOptions.LiveScale"/>
    /// it changes while the slider is dragged, but the mouse keeps being read
    /// at the scale the drag began with (see <see cref="UiScale.Begin"/>):
    /// otherwise the slider moves under the mouse, its value moves with it,
    /// and the menu flickers between two sizes.
    /// </summary>
    private float NextScale(Vector2 size, Vector2 display)
    {
        if (!_liveScale && ImGui.IsAnyMouseDown()) return Scale;
        var fit = MathF.Min(display.X / size.X, display.Y / size.Y);
        var wanted = _skin.Scale * ScreenFactor(display, _dpiScale());
        var next = fit > 0f ? MathF.Min(wanted, MathF.Max(fit, 0.5f)) : wanted;
        if (!ImGui.IsAnyMouseDown()) _mouseScale = next;
        return next;
    }

    private readonly Func<float> _dpiScale;

    /// <summary>
    /// The menu is designed for a 1080 px tall screen at 100 %: other resolutions
    /// scale it to match, and so does Windows' scaling of the monitor the menu is
    /// on (<see cref="ILaniakeaBackend.DpiScale"/>). The larger of the two wins, so a
    /// 1080p laptop at 125 % gets 1.25 and a 4K screen at 150 % keeps 2. At 100 %
    /// only the resolution counts.
    /// </summary>
    internal static float ScreenFactor(Vector2 display, float dpiScale)
    {
        var resolution = display.Y > 0f ? display.Y / DesignHeight : 1f;
        // At 100 % (or unknown) the resolution alone decides, as before: a 720p screen keeps its smaller menu.
        return float.IsFinite(dpiScale) && dpiScale > 1f ? MathF.Max(resolution, MathF.Min(dpiScale, 4f)) : resolution;
    }

    private const float DesignHeight = 1080f;

    // Whole pixels keep 1 px lines and text sharp.
    private static Vector2 ClampToScreen(Vector2 position, Vector2 size, Vector2 display) => new(
        MathF.Round(Math.Clamp(position.X, 0f, MathF.Max(0f, display.X - size.X))),
        MathF.Round(Math.Clamp(position.Y, 0f, MathF.Max(0f, display.Y - size.Y))));
}
