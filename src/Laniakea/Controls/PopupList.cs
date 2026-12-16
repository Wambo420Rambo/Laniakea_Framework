using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea;

// Keyboard navigation and scroll clamping shared by the dropdown, flags and text-list popups.
internal static class PopupList
{
    /// <summary>Moves the highlight with Up/Down (wrapping) and keeps it inside the visible rows.</summary>
    public static bool Navigate(int count, ref int index, ref float scroll, float rowHeight, float bodyHeight)
    {
        if (count <= 0)
        {
            index = -1;
            scroll = 0f;
            return false;
        }

        var moved = false;
        if (index < 0 || index >= count) index = 0;
        if (KeyboardPressed(ImGuiKey.UpArrow) || ImGui.IsKeyPressed(ImGuiKey.GamepadDpadUp, false))
        {
            index = index == 0 ? count - 1 : index - 1;
            moved = true;
        }

        if (KeyboardPressed(ImGuiKey.DownArrow) || ImGui.IsKeyPressed(ImGuiKey.GamepadDpadDown, false))
        {
            index = index == count - 1 ? 0 : index + 1;
            moved = true;
        }

        var top = index * rowHeight;
        var maxScroll = MathF.Max(0f, count * rowHeight - bodyHeight);
        if (top < scroll) scroll = top;
        else if (top + rowHeight > scroll + bodyHeight) scroll = top + rowHeight - bodyHeight;
        scroll = Math.Clamp(scroll, 0f, maxScroll);
        return moved;
    }

    /// <summary>The mouse wheel over the popup scrolls the list.</summary>
    public static void Wheel(ref float scroll, int count, float rowHeight, float bodyHeight)
    {
        if (ImGui.IsWindowHovered())
            scroll -= ImGui.GetIO().MouseWheel * rowHeight * 3f;
        scroll = Math.Clamp(scroll, 0f, MathF.Max(0f, count * rowHeight - bodyHeight));
    }

    public static bool Enter() =>
        KeyboardPressed(ImGuiKey.Enter) || KeyboardPressed(ImGuiKey.KeypadEnter) || ImGui.IsKeyPressed(ImGuiKey.GamepadFaceDown, false);

    private static bool KeyboardPressed(ImGuiKey key) =>
        Host.LaniakeaContext.Current.KeyboardNavigation && ImGui.IsKeyPressed(key, false);

    /// <summary>The rows that fit in <paramref name="body"/>, and which row is first.</summary>
    public static (int First, int Shown) Window(Rect body, float scroll, float rowHeight, int count)
    {
        var shown = Math.Max(1, (int)(body.H / rowHeight));
        var first = Math.Clamp((int)(scroll / rowHeight), 0, Math.Max(0, count - 1));
        return (first, Math.Min(shown, Math.Max(0, count - first)));
    }

    /// <summary>The drawn area of row <paramref name="index"/>, scrolled inside <paramref name="body"/>.</summary>
    public static Rect Row(Rect body, float scroll, float rowHeight, float inset, int index) =>
        new(body.X + inset, body.Y + index * rowHeight - scroll, body.W - inset * 2f, rowHeight);
}
