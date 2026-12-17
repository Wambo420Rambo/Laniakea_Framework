using System.Globalization;
using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>What a <c>[Slider]</c> allows: range, step and how the value is shown.</summary>
public sealed record SliderRange(float Min, float Max, float Step, string? Format, string Suffix)
{
    /// <summary>The value moved onto the step grid and into the range.</summary>
    public float Snap(float value)
    {
        if (Step > 0f)
            value = MathF.Round((value - Min) / Step) * Step + Min;
        return Math.Clamp(value, Min, Max);
    }

    /// <summary>The bare number for typing, e.g. "42" or "0.65" (no suffix; a "%" format shows 0.65 as "65").</summary>
    public string Number(float value)
    {
        var format = Format ?? DefaultFormat();
        var percent = format.Contains('%');
        var digits = new string(format.Where(c => c is '0' or '#' or '.').ToArray());
        return (percent ? value * 100f : value).ToString(digits.Length > 0 ? digits : "0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>Reads a typed number (comma or point, an optional suffix or %). False if it isn't one.</summary>
    public bool TryParse(string text, out float value)
    {
        var format = Format ?? DefaultFormat();
        var cleaned = text.Trim();
        var separator = Host.LaniakeaContext.Current.DisplayCulture.NumberFormat.NumberDecimalSeparator;
        if (separator != ".") cleaned = cleaned.Replace(separator, ".");
        var suffix = Suffix.Trim();
        if (suffix.Length != 0 && cleaned.EndsWith(suffix, StringComparison.Ordinal))
            cleaned = cleaned[..^suffix.Length].TrimEnd();
        if (format.Contains('%') && cleaned.EndsWith('%')) cleaned = cleaned[..^1].TrimEnd();
        if (format.EndsWith('°') && cleaned.EndsWith('°')) cleaned = cleaned[..^1].TrimEnd();
        if (!float.TryParse(cleaned.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)) return false;
        if (format.Contains('%')) value /= 100f;
        return float.IsFinite(value);
    }

    /// <summary>Value text, e.g. "42°", "0.65", "12 ms".</summary>
    public string Text(float value) => value.ToString(Format ?? DefaultFormat(), Host.LaniakeaContext.Current.DisplayCulture) + Suffix;

    // As many decimals as the step has: 0.01 -> "0.00", 0.5 -> "0.0", 1 -> "0".
    private string DefaultFormat()
    {
        if (Step <= 0f) return "0.00";
        var decimals = 0;
        for (var step = Step; decimals < 6 && MathF.Abs(step - MathF.Round(step)) > 1e-4f; step *= 10f)
            decimals++;
        return decimals == 0 ? "0" : "0." + new string('0', decimals);
    }
}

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
internal sealed class IntSliderControl(SliderRange range) : Control<int>
{
    private readonly SliderRange _range = range with
    {
        Step = MathF.Max(1f, MathF.Round(range.Step)),
        Format = range.Format ?? "0",
    };

    private TextCache<float>? _text;

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref int value)
    {
        float asFloat = value;
        SliderView.Draw(context, _range, ref asFloat, _text ??= new TextCache<float>(_range.Text));
        value = (int)MathF.Round(asFloat);
    }

    /// <summary>Keeps the value in the slider's range.</summary>
    public override void Sanitize(ref int value) =>
        value = (int)Math.Clamp(value, MathF.Ceiling(_range.Min), MathF.Floor(_range.Max));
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
        var theme = context.Theme;
        var style = theme.Slider;
        var painter = context.Painter;
        var slot = context.Bounds;

        var track = slot with { W = MathF.Min(style.TrackWidth, slot.W * 0.7f) };
        var valueBox = new Rect(track.Right + 6f, slot.Y, slot.Right - track.Right - 6f, slot.H);

        // Click anywhere on the track to jump there, keep holding to drag.
        var dragging = context.Held(track, out var hovered);
        if (dragging)
        {
            var ratio = Math.Clamp((context.Mouse.X - track.X) / track.W, 0f, 1f);
            value = range.Snap(range.Min + ratio * (range.Max - range.Min));
        }

        else if (Interact.Adjustment(context, track) is var direction && direction != 0)
        {
            var step = range.Step > 0 ? range.Step : (range.Max - range.Min) / 100f;
            value = range.Snap(value + direction * step);
        }

        var filled = Math.Clamp((value - range.Min) / (range.Max - range.Min), 0f, 1f);
        var active = hovered || dragging;

        var rail = new Rect(track.X, track.Center.Y - style.RailHeight * 0.5f, track.W, style.RailHeight);
        var railRadius = style.RailHeight * 0.5f;
        painter.Fill(rail, active ? theme.RailHover : theme.Rail, railRadius);
        painter.Fill(rail with { W = rail.W * filled }, theme.Accent, railRadius);

        // The thumb stays a radius inside the track ends (reference: 5 px).
        var thumbX = Math.Clamp(track.X + track.W * filled, track.X + style.ThumbRadius, track.Right - style.ThumbRadius);
        var thumb = new Vector2(thumbX, track.Center.Y);
        if (active)
        {
            painter.CircleFill(thumb, style.ThumbGlowRadius, Painter.WithAlpha(theme.Accent, 0.16f), 24);
            painter.CircleFill(thumb, style.ThumbHoverRadius, theme.Ink, 24);
        }
        else
        {
            painter.CircleFill(thumb, style.ThumbRadius, theme.Ink, 24);
        }

        DrawValue(context, range, valueBox, ref value, text);
    }

    private static void DrawValue(ControlContext context, SliderRange range, Rect valueBox, ref float value, TextCache<float> cache)
    {
        var theme = context.Theme;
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

        var text = cache.Get(value);
        var width = MathF.Min(valueBox.W, Painter.MeasureLiteral(TextStyle.Caption, text).X + 6f);
        var hit = new Rect(valueBox.Right - width, valueBox.Y + 3f, width, valueBox.H - 6f);
        if (context.Clicked(hit, out var hovered, "value"))
            context.StartTyping(range.Number(value), "value");
        if (hovered)
        {
            context.Painter.Fill(new Rect(hit.X - 2f, hit.Y, hit.W + 4f, hit.H), theme.Hover, theme.BadgeRadius);
            ImGuiNET.ImGui.SetMouseCursor(ImGuiNET.ImGuiMouseCursor.TextInput);
        }
        context.Painter.Literal(TextStyle.Caption, valueBox, text, hovered ? theme.Accent2 : theme.Ink, Align.Right);
    }
}
