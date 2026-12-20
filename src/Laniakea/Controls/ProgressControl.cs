using System.Globalization;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>Draws <see cref="ProgressAttribute"/>: a slider's rail without the thumb, and the value.</summary>
internal sealed class ProgressControl(SliderRange range) : UnboundControl
{
    internal override void Draw(ControlContext context, MemberBinding? member)
    {
        var raw = member?.Get();
        var theme = context.Theme;
        var style = theme.Slider;
        var slot = context.Bounds;
        var track = slot with { W = MathF.Min(style.TrackWidth, slot.W * 0.7f) };
        var rail = new Rect(track.X, track.Center.Y - style.RailHeight * 0.5f, track.W, style.RailHeight);
        var filled = FillOf(raw);
        var radius = style.RailHeight * 0.5f;

        context.Painter.Fill(rail, theme.Rail, radius);
        if (filled > 0f)
            context.Painter.Fill(rail with { W = MathF.Max(rail.H, rail.W * filled) }, theme.Accent, radius);
        var valueBox = new Rect(track.Right + 6f, slot.Y, slot.Right - track.Right - 6f, slot.H);
        context.Painter.Literal(TextStyle.Caption, valueBox, TextOf(raw), theme.Ink, Align.Right); // a value, not text to translate
    }

    // An int or double keeps its precision: through float, 16,777,217 showed as 16,777,216 and 1e39 as ∞.
    internal string TextOf(object? raw) => raw switch
    {
        null => range.Text(0f),
        float value => range.Text(value),
        _ => Convert.ToDouble(raw, CultureInfo.InvariantCulture).ToString(range.Format ?? "0.0", Host.LaniakeaContext.Current.DisplayCulture) + range.Suffix,
    };

    private float FillOf(object? raw)
    {
        var value = raw is null ? 0d : Convert.ToDouble(raw, CultureInfo.InvariantCulture);
        var ratio = (value - range.Min) / ((double)range.Max - range.Min);
        return double.IsNaN(ratio) ? 0f : (float)Math.Clamp(ratio, 0d, 1d);
    }
}
