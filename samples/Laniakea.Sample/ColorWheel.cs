using System.Numerics;
using System.Runtime.CompilerServices;
using Laniakea;
using Laniakea.Rendering;

// A control written only against Laniakea UI's public API (this project has no
// access to Laniakea UI's internals): a hue ring with the colour in the middle.
// Click or drag on the ring to pick a hue; brightness and alpha are kept.

/// <summary>Draws a <see cref="ColorWheelControl"/> for a <c>Vector4</c> colour.</summary>
public sealed class ColorWheelAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute<ColorWheelControl>(line, file);

/// <summary>A hue ring for a <c>Vector4</c> colour.</summary>
public sealed class ColorWheelControl : Control<Vector4>
{
    private const int Segments = 48;

    /// <inheritdoc/>
    public override float Height(Theme theme) => 96f;

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref Vector4 value)
    {
        var bounds = context.Bounds;
        var theme = context.Theme;
        var centre = new Vector2(bounds.Right - bounds.H * 0.5f, bounds.Center.Y);
        var outer = bounds.H * 0.5f - 2f;
        var ring = outer * 0.22f;

        // The ring: one arc per slice of hue.
        for (var i = 0; i < Segments; i++)
        {
            var from = i * MathF.Tau / Segments;
            var to = (i + 1.1f) * MathF.Tau / Segments;
            context.Painter.Arc(centre, outer - ring * 0.5f, from, to, Hue(i / (float)Segments, value.W), ring, 4);
        }

        context.Painter.CircleFill(centre, outer - ring - 4f, value);
        context.Painter.Circle(centre, outer - ring - 4f, theme.Line2);

        var area = new Rect(centre.X - outer, centre.Y - outer, outer * 2f, outer * 2f);
        var held = context.Held(area, out var hovered);
        if (hovered) Tooltip.Show("Drag on the ring to pick a hue");
        if (!held) return;
        var offset = context.Mouse - centre;
        var hue = (MathF.Atan2(offset.Y, offset.X) + MathF.Tau) % MathF.Tau / MathF.Tau;
        value = Hue(hue, value.W);
    }

    /// <inheritdoc/>
    public override void Sanitize(ref Vector4 value) => value = Vector4.Clamp(value, Vector4.Zero, Vector4.One);

    private static Vector4 Hue(float hue, float alpha)
    {
        var h = hue * 6f;
        var x = 1f - MathF.Abs(h % 2f - 1f);
        var (r, g, b) = (int)h switch
        {
            0 => (1f, x, 0f),
            1 => (x, 1f, 0f),
            2 => (0f, 1f, x),
            3 => (0f, x, 1f),
            4 => (x, 0f, 1f),
            _ => (1f, 0f, x),
        };
        return new Vector4(r, g, b, alpha);
    }
}
