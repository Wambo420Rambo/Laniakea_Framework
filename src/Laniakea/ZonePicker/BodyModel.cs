using System.Numerics;
using Laniakea.Rendering;
using static Laniakea.BodyShape;

namespace Laniakea;

/// <summary>
/// Draws the zone picker's mannequin (shapes in <see cref="BodyShape"/>, the
/// offered zones in a <see cref="BodyLayout"/>). Allocates nothing per frame:
/// shapes are moved into place on the stack.
/// </summary>
internal static class BodyModel
{
    public const float Width = BodyShape.Width;
    public const float Height = BodyShape.Height;

    /// <summary>For tests and one-off use: the zone under <paramref name="point"/> for these offered zones.</summary>
    public static Zone? HitTest(Vector2 point, IEnumerable<Zone> zones) => new BodyLayout(zones).HitTest(point);

    // ── Drawing ─────────────────────────────────────────────────────────

    public static void Draw(Painter p, Theme theme, Rect frame, BodyLayout zones, Zone selected, Zone? hover)
    {
        var style = theme.ZonePicker;
        var o = frame.Min;

        p.Fill(frame, style.Frame, theme.CardRadius);
        p.PushClip(frame);

        // Soft violet glow behind the upper body.
        for (var i = 0; i < 12; i++)
        {
            var t = i / 11f;
            p.EllipseFill(o + new Vector2(70, 78), new Vector2(26f + 42f * t, 40f + 74f * t), Painter.WithAlpha(theme.Accent, 0.009f * (1f - t)), 40);
        }

        DrawGuides(p, style, o);
        DrawCorners(p, theme, frame);

        // Arms and legs are one zone each: both limbs light up, with no marker (the pair is the target).
        DrawLimbs(p, theme, o, Legs, Zone.Legs, zones, selected, hover);
        DrawLimbs(p, theme, o, Arms, Zone.Arms, zones, selected, hover);
        DrawTorso(p, theme, o, zones, selected, hover);
        DrawNeck(p, theme, o, zones, selected, hover);
        DrawHead(p, theme, o, zones, selected, hover);


        p.PopClip();
        p.Border(frame, theme.Line, theme.CardRadius);
        p.Line(new Vector2(frame.X + theme.CardRadius, frame.Y + 1f), new Vector2(frame.Right - theme.CardRadius, frame.Y + 1f), theme.FrameHighlight);
    }

    // Selected: brighter plate and Accent2 edge. Hovered (not selected): softer plate and accent edge.
    private static (bool Selected, bool Hot) State(Zone zone, BodyLayout zones, Zone selected, Zone? hover)
    {
        var isSelected = zones.Offers(zone) && selected == zone;
        return (isSelected, zones.Offers(zone) && hover == zone && !isSelected);
    }

    private static void DrawLimbs(Painter p, Theme theme, Vector2 o, Segment[] segments, Zone zone,
        BodyLayout zones, Zone selected, Zone? hover)
    {
        var style = theme.ZonePicker;
        StrokeLimbs(p, o, segments, style.BodyLine, style.LimbFill);

        var (isSelected, isHot) = State(zone, zones, selected, hover);
        if (isSelected || isHot)
            StrokeLimbs(p, o, segments, isHot ? theme.AccentLine : theme.Accent2, isHot ? style.LimbHot : style.LimbSelected);
    }

    // Outline first (1 px wider on each side), then the fill on top.
    private static void StrokeLimbs(Painter p, Vector2 o, Segment[] segments, Vector4 outline, Vector4 fill)
    {
        foreach (var s in segments) p.Capsule(o + s.A, o + s.B, s.Width + 2f, outline);
        foreach (var s in segments) p.Capsule(o + s.A, o + s.B, s.Width, fill);
    }

    private static void DrawTorso(Painter p, Theme theme, Vector2 o, BodyLayout zones, Zone selected, Zone? hover)
    {
        var style = theme.ZonePicker;
        Span<Vector2> outline = stackalloc Vector2[Torso.Length];
        Move(Torso, o, outline);
        p.PolygonFill(outline, style.BodyFill);
        p.Polyline(outline, style.BodyLine, 1f, closed: true);

        var bands = zones.Bands;
        Span<Vector2> shape = stackalloc Vector2[Torso.Length + 4];
        for (var i = 0; i < bands.Length; i++)
        {
            var band = bands[i];
            var (isSelected, isHot) = State(band.Zone, zones, selected, hover);
            if (isSelected || isHot)
                p.PolygonFill(Move(band.Shape, o, shape), isSelected ? style.PlateSelected : style.PlateHot);

            // Divider at the top of every band but the first.
            if (i > 0 && band.TopEdge is var (minX, maxX) && maxX > minX)
                p.Line(o + new Vector2(minX, band.Top), o + new Vector2(maxX, band.Top),
                    isSelected || isHot ? theme.AccentLine : style.BodyLine);

            if (isSelected) DrawReticle(p, theme, o + new Vector2(70f, band.Centre));
        }

        p.Polyline(outline, style.BodyLine, 1f, closed: true);

        // Only the active band carries the accent edge, drawn over the outline.
        foreach (var band in bands)
        {
            var (isSelected, isHot) = State(band.Zone, zones, selected, hover);
            if (isSelected || isHot)
                p.Polyline(Move(band.Shape, o, shape), isSelected ? theme.Accent2 : theme.AccentLine, 1f, closed: true);
        }
    }

    private static void DrawNeck(Painter p, Theme theme, Vector2 o, BodyLayout zones, Zone selected, Zone? hover)
    {
        var style = theme.ZonePicker;
        var (isSelected, isHot) = State(Zone.Neck, zones, selected, hover);
        var rect = Neck.Offset(o.X, o.Y);
        p.Fill(rect, isSelected ? style.PlateSelected : isHot ? style.PlateHot : style.BodyFill, 4f);
        p.Border(rect, isSelected ? theme.Accent2 : isHot ? theme.AccentLine : style.BodyLine, 4f);
        if (isSelected) DrawReticle(p, theme, o + new Vector2(70f, 61f));
    }

    private static void DrawHead(Painter p, Theme theme, Vector2 o, BodyLayout zones, Zone selected, Zone? hover)
    {
        var style = theme.ZonePicker;
        var (isSelected, isHot) = State(Zone.Head, zones, selected, hover);
        var centre = o + HeadCentre;
        p.EllipseFill(centre, HeadRadius, isSelected ? style.PlateSelected : isHot ? style.PlateHot : style.BodyFill);
        p.Ellipse(centre, HeadRadius, isSelected ? theme.Accent2 : isHot ? theme.AccentLine : style.BodyLine);
        p.Line(centre + new Vector2(0f, -16f), centre + new Vector2(0f, 16f), style.Guide);
        if (isSelected) DrawReticle(p, theme, centre);
    }

    // Dashed centre line, shoulder / hip / floor lines, and the shadow under the feet.
    private static void DrawGuides(Painter p, ZonePickerStyle style, Vector2 o)
    {
        for (var y = 10f; y < 348f; y += 8f)
            p.Line(o + new Vector2(70f, y), o + new Vector2(70f, MathF.Min(y + 2f, 348f)), style.Guide);

        p.Line(o + new Vector2(26f, 66f), o + new Vector2(114f, 66f), style.Guide);
        p.Line(o + new Vector2(32f, 182f), o + new Vector2(108f, 182f), style.Guide);
        p.Line(o + new Vector2(22f, 344f), o + new Vector2(118f, 344f), style.Guide);
        p.Line(o + new Vector2(22f, 340f), o + new Vector2(22f, 348f), style.Guide);
        p.Line(o + new Vector2(118f, 340f), o + new Vector2(118f, 348f), style.Guide);

        p.EllipseFill(o + new Vector2(70f, 344f), new Vector2(36f, 4f), style.Ground);
        p.Ellipse(o + new Vector2(70f, 344f), new Vector2(36f, 4f), style.Guide);
    }

    // Viewfinder brackets in the four corners of the frame.
    private static void DrawCorners(Painter p, Theme theme, Rect frame)
    {
        const float inset = 8f;
        const float length = 10f;
        var colour = Painter.WithAlpha(theme.Accent, 0.40f);
        var inner = frame.Inset(inset);
        Bracket(inner.Min, 1f, 1f);
        Bracket(new Vector2(inner.Right, inner.Y), -1f, 1f);
        Bracket(new Vector2(inner.X, inner.Bottom), 1f, -1f);
        Bracket(inner.Max, -1f, -1f);

        void Bracket(Vector2 corner, float dx, float dy)
        {
            p.Line(corner, corner + new Vector2(length * dx, 0f), colour);
            p.Line(corner, corner + new Vector2(0f, length * dy), colour);
        }
    }

    // Glow plus four corner brackets and a dot.
    private static void DrawReticle(Painter p, Theme theme, Vector2 centre)
    {
        const float outer = 10f;
        const float inner = 6f;
        p.CircleFill(centre, 21f, Painter.WithAlpha(theme.Accent, 0.065f), 48);
        Corner(-1f, -1f);
        Corner(1f, -1f);
        Corner(1f, 1f);
        Corner(-1f, 1f);

        void Corner(float sx, float sy)
        {
            var corner = centre + new Vector2(outer * sx, outer * sy);
            p.Line(centre + new Vector2(inner * sx, outer * sy), corner, theme.Accent2, 1.25f);
            p.Line(corner, centre + new Vector2(outer * sx, inner * sy), theme.Accent2, 1.25f);
        }
        p.CircleFill(centre, 1.4f, theme.Accent2, 12);
    }

    // The shape moved by `by`, written into `into`.
    private static ReadOnlySpan<Vector2> Move(Vector2[] points, Vector2 by, Span<Vector2> into)
    {
        for (var i = 0; i < points.Length; i++) into[i] = points[i] + by;
        return into[..points.Length];
    }
}
