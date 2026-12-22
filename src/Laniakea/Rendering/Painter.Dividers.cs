using System.Numerics;

namespace Laniakea.Rendering;

public readonly partial struct Painter
{
    // A square fill's edges on whole pixels. Below 100 % both can round to the
    // same pixel: keep one, or a thin line vanishes.
    private static Rect OnPixels(Rect r)
    {
        var min = UiScale.Rounded(UiScale.ToScreen(r.Min));
        var max = Vector2.Max(UiScale.Rounded(UiScale.ToScreen(r.Max)), min + Vector2.One);
        return Rect.FromPoints(UiScale.ToLayout(min), UiScale.ToLayout(max));
    }

    // One layout unit, quantized once in physical pixels. Keep arbitrary
    // lines, graphs, icons, rounded borders and unscaled drawing untouched.
    internal void Divider(Vector2 start, Vector2 end, Vector4 colour)
    {
        if (!UiScale.Active || (start.X != end.X && start.Y != end.Y))
        {
            Line(start, end, colour);
            return;
        }
        if (start == end || colour.W <= 0f) return;
        var a = UiScale.Rounded(UiScale.ToScreen(start));
        var b = UiScale.Rounded(UiScale.ToScreen(end));
        var width = MathF.Max(1f, MathF.Round(UiScale.Value));
        var extent = start.X == end.X ? new Vector2(width, 0) : new Vector2(0, width);
        var min = Vector2.Min(a, b);
        var max = Vector2.Max(a, b) + extent;
        _list.AddRectFilled(UiScale.ToLayout(min), UiScale.ToLayout(max), C(colour));
    }
}
