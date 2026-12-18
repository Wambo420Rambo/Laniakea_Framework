using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Shell;

/// <summary>
/// The bottom-right corner of the menu: drag it to resize the window,
/// double-click it to go back to the theme's size.
/// </summary>
internal sealed class ResizeGrip(Skin skin, bool showsScaleSetting = false)
{
    private const float Size = 16f;

    private Theme t => skin.Theme;

    /// <summary>True on the frame a drag ends or the size is reset: time to save.</summary>
    public bool Finished { get; private set; }

    /// <summary>True on the frame of a double-click: go back to the theme's size.</summary>
    public bool ResetRequested { get; private set; }

    /// <summary>Draws the grip and returns the window size (100 % units) after this frame's drag.</summary>
    public Vector2 Update(Painter p, Rect window, bool enabled)
    {
        Finished = false;
        ResetRequested = false;
        var grip = new Rect(window.Right - Size, window.Bottom - Size, Size, Size);

        ImGui.SetCursorScreenPos(grip.Min);
        ImGui.InvisibleButton("##resize", grip.Size);
        var hovered = enabled && ImGui.IsItemHovered();
        var held = enabled && ImGui.IsItemActive();
        if (hovered || held) ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeNWSE);
        if (hovered && !held)
            Tooltip.Show(showsScaleSetting
                ? "Resize the window. To scale the text and controls, use Settings > Theme > UI scale."
                : "Resize the window without changing the size of its text and controls.");

        if (hovered && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
        {
            ResetRequested = true;
            Finished = true;
        }
        if (enabled && ImGui.IsItemDeactivated()) Finished = true;

        Draw(p, grip, hovered || held);

        var size = window.Size;
        if (held && ImGui.IsMouseDragging(ImGuiMouseButton.Left, 0f))
            size += UiScale.RealMouseDelta / UiScale.Value; // screen pixels → 100 % units
        return size;
    }

    // Three short diagonal strokes in the corner.
    private void Draw(Painter p, Rect grip, bool lit)
    {
        var colour = lit ? t.Ink2 : t.Ink3;
        var corner = new Vector2(grip.Right - 4f, grip.Bottom - 4f);
        for (var i = 1; i <= 3; i++)
        {
            var d = i * 3.5f;
            p.Line(corner with { X = corner.X - d }, corner with { Y = corner.Y - d }, colour);
        }
    }
}
