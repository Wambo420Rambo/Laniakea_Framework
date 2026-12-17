using ImGuiNET;

namespace Laniakea.Rendering;

/// <summary>
/// Turns rectangles into invisible ImGui items. Every clickable area in Laniakea UI
/// goes through here, so all of them follow the same rules: a click counts on
/// mouse <b>down</b> (like the reference menu), and only the part of the area
/// inside <c>visible</c> can be hovered or clicked.
/// </summary>
internal static class Interact
{
    /// <summary>True on the frame the left button goes down over the visible part of <paramref name="area"/>.</summary>
    public static bool Clicked(string id, Rect area, Rect visible, out bool hovered) =>
        Clicked(id, area, visible, out hovered, out _);

    /// <summary>The same, and <paramref name="rightClicked"/> on the frame the right button goes down over it.</summary>
    public static bool Clicked(string id, Rect area, Rect visible, out bool hovered, out bool rightClicked)
    {
        if (!Submit(id, area, visible, out var activated))
        {
            hovered = false;
            rightClicked = false;
            return false;
        }

        hovered = ImGui.IsItemHovered();
        rightClicked = ImGui.IsItemClicked(ImGuiMouseButton.Right);
        return ImGui.IsItemClicked(ImGuiMouseButton.Left) || (activated && !ImGui.IsMouseReleased(ImGuiMouseButton.Left));
    }

    // Destructive actions use release-inside. Dragging away cancels them.
    internal static bool Released(string id, Rect area, Rect visible, out bool hovered)
    {
        hovered = false;
        if (!Submit(id, area, visible, out var activated)) return false;
        hovered = ImGui.IsItemHovered();
        return activated;
    }

    /// <summary>True while the left button, pressed over the area, is still held (dragging).</summary>
    public static bool Held(string id, Rect area, Rect visible, out bool hovered)
    {
        if (!Submit(id, area, visible, out _))
        {
            hovered = false;
            return false;
        }

        hovered = ImGui.IsItemHovered();
        return ImGui.IsItemActive() && ImGui.IsMouseDown(ImGuiMouseButton.Left);
    }

    // The last item must be the track. A clipped or blocked track submitted no item.
    internal static int Adjustment(ControlContext context, Rect track)
    {
        var visible = track.Intersect(context.VisibleArea);
        if (!context.Enabled || context.Interaction.PopupOpen || visible.W < 1 || visible.H < 1 ||
            !ImGui.GetIO().NavVisible || !ImGui.IsItemFocused()) return 0;
        var keyboard = context.Interaction.Context.KeyboardNavigation;
        if ((keyboard && (ImGui.IsKeyPressed(ImGuiKey.Minus) || ImGui.IsKeyPressed(ImGuiKey.KeypadSubtract))) ||
            ImGui.IsKeyPressed(ImGuiKey.GamepadL1)) return -1;
        if ((keyboard && (ImGui.IsKeyPressed(ImGuiKey.Equal) || ImGui.IsKeyPressed(ImGuiKey.KeypadAdd))) ||
            ImGui.IsKeyPressed(ImGuiKey.GamepadR1)) return 1;
        return 0;
    }

    public static void HandCursor() => ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

    // ImGui asserts on zero-size buttons, so areas outside the visible part are not submitted.
    private static bool Submit(string id, Rect area, Rect visible, out bool activated)
    {
        activated = false;
        var part = area.Intersect(visible);
        if (part.W < 1f || part.H < 1f) return false;

        ImGui.SetCursorScreenPos(part.Min);
        activated = ImGui.InvisibleButton(id, part.Size, ImGuiButtonFlags.EnableNav);
        if (ImGui.GetIO().NavVisible && ImGui.IsItemFocused())
        {
            var painter = new Painter(ImGui.GetWindowDrawList());
            painter.Border(part.Inset(-2), ImGui.GetStyle().Colors[(int)ImGuiCol.NavCursor], 4f);
        }
        return true;
    }
}
