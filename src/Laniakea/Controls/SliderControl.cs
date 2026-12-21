using System.Globalization;
using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>Slider for a <c>float</c>. Click or drag the track.</summary>
internal sealed class FloatSliderControl(SliderRange range) : Control<float>
{
    private readonly TextCache<float> _text = new(range.Text);

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref float value) => SliderView.Draw(context, range, ref value, _text);

    /// <summary>Keeps the value in the slider's range (a NaN or infinity becomes the minimum).</summary>
    public override void Sanitize(ref float value) =>
        value = float.IsFinite(value) ? Math.Clamp(value, range.Min, range.Max) : range.Min;
}

/// <summary>Slider for an <c>int</c>. Same look; the value moves in whole steps (1 by default).</summary>
internal sealed class IntSliderControl(SliderRange range, int? minimum = null, int? maximum = null) : Control<int>
{
    private readonly SliderRange _range = range with
    {
        Step = MathF.Max(1f, MathF.Round(range.Step)),
        Format = range.Format ?? "0",
    };

    // The whole numbers the range allows, worked out once in int: a float can't hold every int above 2^24.
    private readonly int _low = minimum ?? int.CreateSaturating(MathF.Ceiling(range.Min));
    private readonly int _high = maximum ?? int.CreateSaturating(MathF.Floor(range.Max));

    private TextCache<int>? _text;

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref int value) =>
        SliderView.DrawWhole(context, _range, _low, _high, ref value, _text ??= new TextCache<int>(_range.TextWhole));

    /// <summary>Keeps the value in the slider's range.</summary>
    public override void Sanitize(ref int value) => value = Math.Clamp(value, _low, Math.Max(_low, _high));
}

/// <summary>
/// The one slider drawing shared by the float and int controls (reference
/// <c>DrawFloatSlider</c>): rail and thumb on the left, the value on the right.
/// Clicking the value opens a box to type an exact number (Enter applies, Esc cancels).
/// </summary>
public static class SliderView
{
    /// <summary>Draws Laniakea UI's slider in the context's bounds: rail and thumb, with the value (from <paramref name="text"/>) on the right; clicking the value lets the user type one.</summary>
    public static void Draw(ControlContext context, SliderRange range, ref float value, TextCache<float> text)
    {
        var (track, valueBox) = Layout(context);

        // Click anywhere on the track to jump there, keep holding to drag.
        var dragging = context.Held(track, out var hovered);
        if (dragging)
        {
            var ratio = Math.Clamp((context.Mouse.X - track.X) / track.W, 0f, 1f);
            value = range.At(ratio);
        }

        else if (Interact.Adjustment(context, track) is var direction && direction != 0)
        {
            value = range.Move(value, direction);
        }

        // An empty range (Min == Max) has nothing to fill: 0/0 would draw NaN.
        var filled = range.Fraction(value);
        Paint(context, track, filled, hovered || dragging);
        DrawValue(context, range, valueBox, ref value, text);
    }

    /// <summary>
    /// The int slider: the same look, with every value worked out in whole numbers between
    /// <paramref name="low"/> and <paramref name="high"/>, so ints a float can't hold stay exact.
    /// The value is only written when the user moves it.
    /// </summary>
    internal static void DrawWhole(ControlContext context, SliderRange range, int low, int high, ref int value, TextCache<int> text)
    {
        var (track, valueBox) = Layout(context);
        high = Math.Max(low, high);
        var step = Math.Max(1L, (long)range.Step);

        var dragging = context.Held(track, out var hovered);
        if (dragging)
        {
            var ratio = Math.Clamp((context.Mouse.X - track.X) / track.W, 0f, 1f);
            value = SnapWhole(low + Math.Round(ratio * ((double)high - low), MidpointRounding.AwayFromZero), low, high, step);
        }
        else if (Interact.Adjustment(context, track) is var direction && direction != 0)
        {
            value = SnapWhole((double)value + direction * step, low, high, step);
        }

        var filled = high > low ? (float)Math.Clamp(((double)value - low) / ((double)high - low), 0d, 1d) : 0f;
        Paint(context, track, filled, hovered || dragging);

        if (context.Typing("value"))
        {
            var box = new Rect(valueBox.X - 4f, valueBox.Y + 2f, valueBox.W + 4f, valueBox.H - 4f);
            if (context.TypeBox(box, out var typed, "value", 16))
            {
                if (range.TryParseWhole(typed, out var parsed)) value = SnapWhole(parsed, low, high, step);
                else Host.Notifications.Show("Invalid number. The previous value was kept.", NoticeKind.Error);
            }
            return;
        }
        if (ValueHit(context, valueBox, text.Get(value)))
            context.StartTyping(range.NumberWhole(value), "value");
    }

    // On the step grid from low, then inside low..high; long math, so nothing overflows.
    private static int SnapWhole(double value, int low, int high, long step)
    {
        if (double.IsNaN(value)) return low;
        if (value <= low) return low;
        if (value >= high) return high;
        var offset = Math.Round((Math.Clamp(value, low, high) - low) / step, MidpointRounding.AwayFromZero) * step;
        var snapped = (long)low + (long)offset;
        return (int)Math.Clamp(snapped, low, high);
    }

    private static (Rect Track, Rect ValueBox) Layout(ControlContext context)
    {
        var slot = context.Bounds;
        var track = slot with { W = MathF.Min(context.Theme.Slider.TrackWidth, slot.W * 0.7f) };
        return (track, new Rect(track.Right + 6f, slot.Y, slot.Right - track.Right - 6f, slot.H));
    }

    /// <summary>
    /// Where a thumb's centre goes: a radius inside the track ends, or the
    /// middle of a track narrower than two radii (Math.Clamp would throw there).
    /// </summary>
    internal static float ThumbX(float x, Rect track, float radius)
    {
        var (low, high) = (track.X + radius, track.Right - radius);
        return high >= low ? MathF.Min(MathF.Max(x, low), high) : track.Center.X;
    }

    private static void Paint(ControlContext context, Rect track, float filled, bool active)
    {
        var theme = context.Theme;
        var style = theme.Slider;
        var painter = context.Painter;
        var rail = new Rect(track.X, track.Center.Y - style.RailHeight * 0.5f, track.W, style.RailHeight);
        var railRadius = style.RailHeight * 0.5f;
        painter.Fill(rail, active ? theme.RailHover : theme.Rail, railRadius);
        painter.Fill(rail with { W = rail.W * filled }, theme.Accent, railRadius);

        // The thumb stays a radius inside the track ends (reference: 5 px).
        var thumb = new Vector2(ThumbX(track.X + track.W * filled, track, style.ThumbRadius), track.Center.Y);
        if (active)
        {
            painter.CircleFill(thumb, style.ThumbGlowRadius, Painter.WithAlpha(theme.Accent, 0.16f), 24);
            painter.CircleFill(thumb, style.ThumbHoverRadius, theme.Ink, 24);
        }
        else
        {
            painter.CircleFill(thumb, style.ThumbRadius, theme.Ink, 24);
        }

    }

    private static void DrawValue(ControlContext context, SliderRange range, Rect valueBox, ref float value, TextCache<float> cache)
    {
        if (context.Typing("value"))
        {
            var box = new Rect(valueBox.X - 4f, valueBox.Y + 2f, valueBox.W + 4f, valueBox.H - 4f);
            if (context.TypeBox(box, out var typed, "value", 16))
            {
                if (range.TryParse(typed, out var parsed)) value = range.Snap(parsed);
                else Host.Notifications.Show("Invalid number. The previous value was kept.", NoticeKind.Error);
            }
            return;
        }

        if (ValueHit(context, valueBox, cache.Get(value)))
            context.StartTyping(range.Number(value), "value");
    }

    // The value text on the right; true when it is clicked (to type a number).
    private static bool ValueHit(ControlContext context, Rect valueBox, string text)
    {
        var theme = context.Theme;
        var width = MathF.Min(valueBox.W, Painter.MeasureLiteral(TextStyle.Caption, text).X + 6f);
        var hit = new Rect(valueBox.Right - width, valueBox.Y + 3f, width, valueBox.H - 6f);
        var clicked = context.Clicked(hit, out var hovered, "value");
        if (hovered)
        {
            context.Painter.Fill(new Rect(hit.X - 2f, hit.Y, hit.W + 4f, hit.H), theme.Hover, theme.BadgeRadius);
            ImGuiNET.ImGui.SetMouseCursor(ImGuiNET.ImGuiMouseCursor.TextInput);
        }
        context.Painter.Literal(TextStyle.Caption, valueBox, text, hovered ? theme.Accent2 : theme.Ink, Align.Right);
        return clicked;
    }
}
