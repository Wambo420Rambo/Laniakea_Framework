using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// Range slider for a <c>Vector2</c> (<c>X</c> low, <c>Y</c> high): one rail,
/// two handles. Pressing the rail grabs the nearer handle; the handles can't cross.
/// </summary>
internal sealed class RangeSliderControl(SliderRange range) : Control<Vector2>
{
    private int _dragging = -1; // 0 = low handle, 1 = high handle

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref Vector2 value)
    {
        var theme = context.Theme;
        var style = theme.Slider;
        var painter = context.Painter;
        var slot = context.Bounds;
        var track = slot with { W = MathF.Min(style.TrackWidth, slot.W * 0.6f) };
        var valueBox = new Rect(track.Right + 6f, slot.Y, slot.Right - track.Right - 6f, slot.H);

        value = Ordered(value);
        float XOf(float v) => track.X + track.W * Math.Clamp((v - range.Min) / (range.Max - range.Min), 0f, 1f);

        var held = context.Held(track, out var hovered);
        if (!held) _dragging = -1;
        else
        {
            var mouse = context.Mouse.X;
            if (_dragging < 0)
                _dragging = MathF.Abs(mouse - XOf(value.X)) <= MathF.Abs(mouse - XOf(value.Y)) ? 0 : 1;
            var at = range.Snap(range.Min + Math.Clamp((mouse - track.X) / track.W, 0f, 1f) * (range.Max - range.Min));
            value = _dragging == 0 ? value with { X = MathF.Min(at, value.Y) } : value with { Y = MathF.Max(at, value.X) };
        }

        var rail = new Rect(track.X, track.Center.Y - style.RailHeight * 0.5f, track.W, style.RailHeight);
        var radius = style.RailHeight * 0.5f;
        var low = XOf(value.X);
        var high = XOf(value.Y);
        painter.Fill(rail, hovered || held ? theme.RailHover : theme.Rail, radius);
        painter.Fill(new Rect(low, rail.Y, high - low, rail.H), theme.Accent, radius);

        for (var i = 0; i < 2; i++)
        {
            var x = Math.Clamp(i == 0 ? low : high, track.X + style.ThumbRadius, track.Right - style.ThumbRadius);
            var thumb = new Vector2(x, track.Center.Y);
            if (_dragging == i)
            {
                painter.CircleFill(thumb, style.ThumbGlowRadius, Painter.WithAlpha(theme.Accent, 0.16f), 24);
                painter.CircleFill(thumb, style.ThumbHoverRadius, theme.Ink, 24);
            }
            else
            {
                painter.CircleFill(thumb, style.ThumbRadius, theme.Ink, 24);
            }
        }

        painter.Text(TextStyle.Caption, valueBox, (_text ??= new TextCache<Vector2>(Text)).Get(value), theme.Ink, Align.Right);
    }

    private TextCache<Vector2>? _text;

    /// <summary>"10 – 120 m": the suffix once, at the end.</summary>
    internal string Text(Vector2 value)
    {
        var suffix = range.Suffix;
        var plain = range with { Suffix = "" };
        return $"{plain.Text(value.X)} – {plain.Text(value.Y)}{suffix}";
    }

    /// <summary>Keeps both ends in range and finite, low first.</summary>
    public override void Sanitize(ref Vector2 value) => value = Ordered(value);

    // In range, finite, low first.
    private Vector2 Ordered(Vector2 value)
    {
        float Clamp(float v) => float.IsFinite(v) ? Math.Clamp(v, range.Min, range.Max) : range.Min;
        var (a, b) = (Clamp(value.X), Clamp(value.Y));
        return new Vector2(MathF.Min(a, b), MathF.Max(a, b));
    }
}
