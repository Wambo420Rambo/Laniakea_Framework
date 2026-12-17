using System.Numerics;
using ImGuiNET;
using Laniakea.Input;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// A control's popup while it is being drawn: a panel on top of the whole
/// menu. Get one from <see cref="ControlContext.Popup"/> inside a <c>using</c>.
/// </summary>
public readonly ref struct PopupContext
{
    private const ImGuiWindowFlags Flags =
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
        ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse |
        ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoBackground;

    private readonly string _id;
    private readonly Interaction _interaction;

    internal PopupContext(Theme theme, Rect bounds, string id, Interaction interaction)
    {
        Theme = theme;
        Bounds = bounds;
        _id = id;
        _interaction = interaction;
        interaction.LastPopupBounds = bounds;

        // A separate ImGui window: drawn above the menu, not clipped by the page,
        // and it takes the mouse from whatever is underneath.
        var window = UiScale.Cover(bounds);
        ImGui.SetNextWindowPos(window.Min, ImGuiCond.Always);
        ImGui.SetNextWindowSize(window.Size, ImGuiCond.Always);
        ImGui.SetNextWindowFocus();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.Begin("##menu.popup", Flags);

        UiScale.Track(ImGui.GetWindowDrawList());
        // Like the menu window: clip to the popup's own layout rectangle, not to the
        // screen in layout coordinates (a scaled-down menu's popup lies past it).
        ImGui.PushClipRect(bounds.Min, bounds.Max, false);
        Painter = new Painter(ImGui.GetWindowDrawList());
        Painter.Fill(bounds, theme.Popup, theme.CardRadius);
        Painter.Border(bounds, theme.Line2, theme.CardRadius);
    }

    /// <summary>Draws inside the popup.</summary>
    public Painter Painter { get; }
    /// <summary>The theme to draw with.</summary>
    public Theme Theme { get; }

    /// <summary>The popup's area. Lay the content out from this: it may have moved above the control to stay on screen.</summary>
    public Rect Bounds { get; }

    /// <summary>Mouse position in screen pixels.</summary>
    public Vector2 Mouse => ImGui.GetIO().MousePos;

    /// <summary>Like <see cref="ControlContext.Clicked"/>, for areas inside the popup.</summary>
    public bool Clicked(Rect area, out bool hovered, string part = "")
        => Interact.Clicked(_interaction.Context.Id(_id, part), area, Bounds, out hovered);

    internal bool Released(Rect area, out bool hovered, string part) =>
        Interact.Released(_interaction.Context.Id(_id, part), area, Bounds, out hovered);

    /// <summary>Like <see cref="ControlContext.Held"/>, for areas inside the popup (dragging).</summary>
    public bool Held(Rect area, out bool hovered, string part = "")
        => Interact.Held(_interaction.Context.Id(_id, part), area, Bounds, out hovered);

    /// <summary>Closes the popup (after the user picked something).</summary>
    public void Close() => _interaction.ClosePopup();

    /// <summary>Ends the popup. A click outside it, or Esc, closes it.</summary>
    public void Dispose()
    {
        var clickedOutside = ImGui.GetFrameCount() != _interaction.PopupOpenedFrame
            && ImGui.IsMouseClicked(ImGuiMouseButton.Left)
            // An item pressed inside the popup (a check box) makes plain IsWindowHovered false, which closed the popup on every pick.
            && !ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem);
        if (clickedOutside || ImGui.IsKeyPressed(ImGuiKey.Escape) || ImGui.IsKeyPressed(ImGuiKey.GamepadFaceRight, false))
            _interaction.ClosePopup();

        ImGui.PopClipRect();
        ImGui.End();
        ImGui.PopStyleVar(2);
    }
}
