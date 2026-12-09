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
        if (!Submit(id, area, visible))
        {
            hovered = false;
            rightClicked = false;
            return false;
        }

        hovered = ImGui.IsItemHovered();
        rightClicked = ImGui.IsItemClicked(ImGuiMouseButton.Right);
        return ImGui.IsItemClicked(ImGuiMouseButton.Left);
    }

    /// <summary>True while the left button, pressed over the area, is still held (dragging).</summary>
    public static bool Held(string id, Rect area, Rect visible, out bool hovered)
    {
        if (!Submit(id, area, visible))
        {
            hovered = false;
            return false;
        }

        hovered = ImGui.IsItemHovered();
        return ImGui.IsItemActive();
    }

    public static void HandCursor() => ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

    // ImGui asserts on zero-size buttons, so areas outside the visible part are not submitted.
    private static bool Submit(string id, Rect area, Rect visible)
    {
        var part = area.Intersect(visible);
        if (part.W < 1f || part.H < 1f) return false;

        ImGui.SetCursorScreenPos(part.Min);
        ImGui.InvisibleButton(id, part.Size);
        return true;
    }
}
