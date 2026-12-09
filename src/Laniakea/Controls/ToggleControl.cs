using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// On/off switch, right-aligned and vertically centred in the row. Clicking
/// the track flips the value (on mouse down, like the reference).
/// </summary>
internal sealed class ToggleControl : Control<bool>
{
    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref bool value)
    {
        var theme = context.Theme;
        var style = theme.Toggle;
        var painter = context.Painter;
        var slot = context.Bounds;

        var track = new Rect(slot.Right - style.Width, slot.Y + (slot.H - style.Height) * 0.5f, style.Width, style.Height);
        if (context.Clicked(track, out var hovered))
            value = !value;

        var radius = track.H * 0.5f;
        if (value)
            painter.Fill(track.Inset(-style.GlowSize), theme.AccentGlow, radius + style.GlowSize);
        painter.Fill(track, value ? theme.Accent : theme.Surface3, radius);
        painter.Border(track, value ? theme.Accent2Line : hovered ? theme.AccentLine : theme.Line2, radius);

        // The knob sits one radius in from the end it is on.
        var knobX = value ? track.Right - radius : track.X + radius;
        painter.CircleFill(new Vector2(knobX, track.Center.Y), style.KnobRadius, value ? theme.Ink : theme.Ink3, segments: 24);
    }
}
