using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>Draws <see cref="ProgressAttribute"/>: a slider's rail without the thumb, and the value.</summary>
internal sealed class ProgressControl(SliderRange range) : UnboundControl
{
    internal override void Draw(ControlContext context, MemberBinding? member)
    {
        var value = Convert.ToSingle(member?.Get() ?? 0f);
        var theme = context.Theme;
        var style = theme.Slider;
        var slot = context.Bounds;
        var track = slot with { W = MathF.Min(style.TrackWidth, slot.W * 0.7f) };
        var rail = new Rect(track.X, track.Center.Y - style.RailHeight * 0.5f, track.W, style.RailHeight);
        var filled = Math.Clamp((value - range.Min) / (range.Max - range.Min), 0f, 1f);
        var radius = style.RailHeight * 0.5f;

        context.Painter.Fill(rail, theme.Rail, radius);
        if (filled > 0f)
            context.Painter.Fill(rail with { W = MathF.Max(rail.H, rail.W * filled) }, theme.Accent, radius);
        var valueBox = new Rect(track.Right + 6f, slot.Y, slot.Right - track.Right - 6f, slot.H);
        context.Painter.Text(TextStyle.Caption, valueBox, range.Text(value), theme.Ink, Align.Right);
    }
}
