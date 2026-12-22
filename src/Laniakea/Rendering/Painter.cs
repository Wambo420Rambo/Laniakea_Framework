using System.Numerics;
using ImGuiNET;

namespace Laniakea.Rendering;

/// <summary>
/// Thin drawing layer over an ImGui draw list. Text is always drawn at the
/// size its font was baked at and on whole pixels, which keeps it crisp.
/// Controls get one through <see cref="ControlContext.Painter"/>.
/// </summary>
public readonly partial struct Painter
{
    private readonly ImDrawListPtr _list;
    private readonly float _opacity;

    internal Painter(ImDrawListPtr list, float opacity = 1f)
    {
        _list = list;
        _opacity = opacity;
    }

    /// <summary>
    /// A painter that draws everything at <paramref name="opacity"/> (0–1) of
    /// its normal strength. Laniakea UI uses it to dim rows that are turned off.
    /// </summary>
    public Painter Faded(float opacity) => new(_list, _opacity * Math.Clamp(opacity, 0f, 1f));

    /// <summary>Size of the screen the overlay covers, in pixels (for drawing in <see cref="LaniakeaOptions.OnDraw"/>).</summary>
    public static Vector2 ScreenSize => ImGui.GetIO().DisplaySize;

    /// <summary>Colour with a different opacity, e.g. <c>Painter.WithAlpha(theme.Accent, 0.16f)</c>.</summary>
    public static Vector4 WithAlpha(Vector4 colour, float alpha) => colour with { W = alpha };

    internal static uint U32(Vector4 colour) => ImGui.ColorConvertFloat4ToU32(colour);

    private uint C(Vector4 colour) => U32(_opacity >= 1f ? colour : colour with { W = colour.W * _opacity });

    // ── Shapes ──────────────────────────────────────────────────────────

    /// <summary>Fills a rectangle, with rounded corners if <paramref name="radius"/> is above 0.</summary>
    public void Fill(Rect r, Vector4 colour, float radius = 0f, Corners corners = Corners.All)
    {
        if (colour.W <= 0f) return;
        if (radius == 0f && UiScale.Active && r.W >= 1f && r.H >= 1f) r = OnPixels(r);
        _list.AddRectFilled(r.Min, r.Max, C(colour), radius, ToImGui(corners));
    }

    /// <summary>Outlines a rectangle, with rounded corners if <paramref name="radius"/> is above 0.</summary>
    public void Border(Rect r, Vector4 colour, float radius = 0f, float thickness = 1f, Corners corners = Corners.All)
    {
        if (colour.W <= 0f) return;
        _list.AddRect(r.Min, r.Max, C(colour), radius, ToImGui(corners), thickness);
    }

    /// <summary>Rectangle with a colour per corner, blended across (no rounding).</summary>
    public void GradientFill(Rect r, Vector4 topLeft, Vector4 topRight, Vector4 bottomRight, Vector4 bottomLeft)
        => _list.AddRectFilledMultiColor(r.Min, r.Max, C(topLeft), C(topRight), C(bottomRight), C(bottomLeft));

    /// <summary>Draws a line.</summary>
    public void Line(Vector2 a, Vector2 b, Vector4 colour, float thickness = 1f)
        => _list.AddLine(a, b, C(colour), thickness);

    /// <summary>Outlines a circle.</summary>
    public void Circle(Vector2 centre, float radius, Vector4 colour, float thickness = 1f, int segments = 32)
        => _list.AddCircle(centre, radius, C(colour), segments, thickness);

    /// <summary>Fills a circle.</summary>
    public void CircleFill(Vector2 centre, float radius, Vector4 colour, int segments = 32)
        => _list.AddCircleFilled(centre, radius, C(colour), segments);

    /// <summary>Outlines an ellipse.</summary>
    public void Ellipse(Vector2 centre, Vector2 radius, Vector4 colour, float thickness = 1f, int segments = 32)
        => _list.AddEllipse(centre, radius, C(colour), 0f, segments, thickness);

    /// <summary>Fills an ellipse.</summary>
    public void EllipseFill(Vector2 centre, Vector2 radius, Vector4 colour, int segments = 32)
        => _list.AddEllipseFilled(centre, radius, C(colour), 0f, segments);

    /// <summary>Line through <paramref name="points"/>; <paramref name="closed"/> joins the last point to the first.</summary>
    public void Polyline(Vector2[] points, Vector4 colour, float thickness = 1f, bool closed = false)
    {
        if (points.Length < 2) return;
        _list.AddPolyline(ref points[0], points.Length, C(colour), closed ? ImDrawFlags.Closed : ImDrawFlags.None, thickness);
    }

    /// <summary>Filled shape through <paramref name="points"/>, convex or not (no self-crossing).</summary>
    public void PolygonFill(Vector2[] points, Vector4 colour) => PolygonFill(points.AsSpan(), colour);

    /// <summary>The same, from a span (a stackalloc'd or moved copy of a shape, with no allocation).</summary>
    public void PolygonFill(ReadOnlySpan<Vector2> points, Vector4 colour)
    {
        if (points.Length < 3) return;
        _list.AddConcavePolyFilled(ref System.Runtime.InteropServices.MemoryMarshal.GetReference(points), points.Length, C(colour));
    }

    /// <summary>Lines through <paramref name="points"/>, from a span.</summary>
    public void Polyline(ReadOnlySpan<Vector2> points, Vector4 colour, float thickness = 1f, bool closed = false)
    {
        if (points.Length < 2) return;
        _list.AddPolyline(ref System.Runtime.InteropServices.MemoryMarshal.GetReference(points), points.Length, C(colour),
            closed ? ImDrawFlags.Closed : ImDrawFlags.None, thickness);
    }

    /// <summary>Thick line with round ends, like a stroked SVG line with round caps.</summary>
    public void Capsule(Vector2 a, Vector2 b, float width, Vector4 colour)
    {
        _list.AddLine(a, b, C(colour), width);
        CircleFill(a, width * 0.5f, colour, 16);
        CircleFill(b, width * 0.5f, colour, 16);
    }

    /// <summary>Filled convex shape through <paramref name="points"/>.</summary>
    public void ConvexFill(Vector2[] points, Vector4 colour) => ConvexFill(points.AsSpan(), colour);

    /// <summary>The same, from a span (a <c>[..]</c> list of points passed here is made on the stack).</summary>
    public void ConvexFill(ReadOnlySpan<Vector2> points, Vector4 colour)
    {
        if (points.Length < 3) return;
        _list.AddConvexPolyFilled(ref System.Runtime.InteropServices.MemoryMarshal.GetReference(points), points.Length, C(colour));
    }

    /// <summary>Arc of a circle, angles in radians, 0 = right, clockwise.</summary>
    public void Arc(Vector2 centre, float radius, float from, float to, Vector4 colour, float thickness = 1f, int segments = 24)
    {
        _list.PathArcTo(centre, radius, from, to, segments);
        _list.PathStroke(C(colour), ImDrawFlags.None, thickness);
    }

    /// <summary>Fills a diamond (a square turned 45 degrees).</summary>
    public void Diamond(Vector2 centre, float radius, Vector4 colour) => ConvexFill(
    [
        new Vector2(centre.X, centre.Y - radius),
        new Vector2(centre.X + radius, centre.Y),
        new Vector2(centre.X, centre.Y + radius),
        new Vector2(centre.X - radius, centre.Y),
    ], colour);

    /// <summary>
    /// Three-stop vertical gradient with rounded left corners. ImGui has no
    /// rounded gradient, so it is drawn as thin strips.
    /// </summary>
    public void VerticalGradientLeftRounded(Rect r, Vector4 top, Vector4 middle, Vector4 bottom,
        float radius, float middleAt = 0.6f, int strips = 40)
    {
        var stripHeight = r.H / strips;
        // Overlapping strips hide seams, but would show as lines on a see-through gradient.
        var overlap = MathF.Min(top.W, MathF.Min(middle.W, bottom.W)) >= 1f ? 0.5f : 0f;
        for (var i = 0; i < strips; i++)
        {
            var at = i / (float)strips;
            var colour = at < middleAt
                ? Vector4.Lerp(top, middle, at / middleAt)
                : Vector4.Lerp(middle, bottom, (at - middleAt) / (1f - middleAt));

            var corners = i == 0 ? Corners.TopLeft : i == strips - 1 ? Corners.BottomLeft : Corners.None;
            var y0 = r.Y + stripHeight * i;
            var y1 = i == strips - 1 ? r.Bottom : y0 + stripHeight + overlap;
            Fill(new Rect(r.X, y0, r.W, y1 - y0), colour, radius, corners);
        }
    }

    // ── Scaling ─────────────────────────────────────────────────────────

    /// <summary>How many vertices the draw list holds; pass it to <see cref="ScaleSince"/>.</summary>
    internal int VertexCount => _list.VtxBuffer.Size;

    /// <summary>Makes everything drawn since <paramref name="from"/> bigger or smaller around <paramref name="anchor"/>.</summary>
    internal unsafe void ScaleSince(int from, Vector2 anchor, float scale)
    {
        if (MathF.Abs(scale - 1f) < 0.001f) return;
        var vertices = (ImDrawVert*)_list.VtxBuffer.Data;
        for (var i = from; i < _list.VtxBuffer.Size; i++)
            vertices[i].pos = anchor + (vertices[i].pos - anchor) * scale;
    }

    // ── Clipping ────────────────────────────────────────────────────────

    /// <summary>Only draws inside <paramref name="area"/> until <see cref="PopClip"/>.</summary>
    public void PushClip(Rect area) => _list.PushClipRect(area.Min, area.Max, true);

    /// <summary>Ends the clip started by <see cref="PushClip"/>.</summary>
    public void PopClip() => _list.PopClipRect();

    // ── Text ────────────────────────────────────────────────────────────

    private static ImDrawFlags ToImGui(Corners corners) => corners switch
    {
        // ImGui reads "no corner flags" as "all corners", so None needs its own flag.
        Corners.None => ImDrawFlags.RoundCornersNone,
        _ => ((corners & Corners.TopLeft) != 0 ? ImDrawFlags.RoundCornersTopLeft : 0)
             | ((corners & Corners.TopRight) != 0 ? ImDrawFlags.RoundCornersTopRight : 0)
             | ((corners & Corners.BottomLeft) != 0 ? ImDrawFlags.RoundCornersBottomLeft : 0)
             | ((corners & Corners.BottomRight) != 0 ? ImDrawFlags.RoundCornersBottomRight : 0),
    };
}
