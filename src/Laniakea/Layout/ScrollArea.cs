using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Layout;

/// <summary>
/// Vertical scrolling for content taller than its viewport: the mouse wheel
/// scrolls while the mouse is over it, and a thin bar shows where you are.
/// </summary>
internal sealed class ScrollArea(Skin skin)
{
    private Theme t => skin.Theme;

    /// <summary>How far the content is scrolled up, in pixels.</summary>
    public float Offset { get; private set; }

    /// <summary>Jumps to <paramref name="offset"/> (kept in range on the next <see cref="Update"/>).</summary>
    public void ScrollTo(float offset) => Offset = offset;

    /// <summary>Applies the mouse wheel and keeps the offset in range. Call once per frame before drawing.</summary>
    public void Update(Rect viewport, float contentHeight, bool enabled, bool pageKeys = false)
    {
        var max = MathF.Max(0f, contentHeight - viewport.H);
        var wheel = ImGui.GetIO().MouseWheel;
        if (enabled && wheel != 0f && ImGui.IsWindowHovered() && viewport.Contains(ImGui.GetIO().MousePos))
            Offset -= wheel * t.ScrollStep;

        if (enabled && pageKeys && Host.LaniakeaContext.Current.KeyboardNavigation && !ImGui.GetIO().WantTextInput)
        {
            if (ImGui.IsKeyPressed(ImGuiKey.PageUp)) Offset -= viewport.H * 0.9f;
            if (ImGui.IsKeyPressed(ImGuiKey.PageDown)) Offset += viewport.H * 0.9f;
        }
        Offset = MathF.Round(Math.Clamp(Offset, 0f, max));
    }

    /// <summary>Draws the bar along the right edge of <paramref name="viewport"/> if the content scrolls.</summary>
    public void DrawBar(Painter p, Rect viewport, float contentHeight, float gap)
    {
        if (contentHeight <= viewport.H) return;

        var height = MathF.Max(24f, viewport.H * viewport.H / contentHeight);
        var travel = viewport.H - height;
        var y = viewport.Y + travel * Offset / (contentHeight - viewport.H);
        var x = viewport.Right + (gap - t.ScrollBarWidth) * 0.5f;
        p.Fill(new Rect(x, y, t.ScrollBarWidth, height), t.Line2, t.ScrollBarWidth * 0.5f);
    }
}
