using System.Numerics;
using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra.Controls;

/// <summary>Five lights to pick the accent from: <c>[AccentPicker] public Vector4 Accent</c>.</summary>
public sealed class AccentPickerAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute<AccentPickerControl>(line, file);

/// <summary>A short list instead of the full colour picker: every colour here is bright enough to read on Astra's dark glass.</summary>
public sealed class AccentPickerControl : Control<Vector4>
{
    public static readonly Vector4 Violet = Theme.Rgb(0x9257FF);

    private static readonly (string Name, Vector4 Colour)[] Colours =
        [("Violet", Violet), ("Cyan", Theme.Rgb(0x35C8F0)), ("Rose", Theme.Rgb(0xFF5FA8)), ("Amber", Theme.Rgb(0xFFB04A)), ("Mint", Theme.Rgb(0x3FDDA0))];

    public override void Draw(ControlContext context, ref Vector4 value)
    {
        var (theme, painter, bounds) = (context.Theme, context.Painter, context.Bounds);
        var step = bounds.W / Colours.Length;
        for (var i = 0; i < Colours.Length; i++)
        {
            var (name, colour) = Colours[i];
            var area = new Rect(bounds.X + i * step, bounds.Y, step, bounds.H);
            if (context.Clicked(area, out var hovered, part: name)) value = colour;
            if (hovered) Tooltip.Show(name);

            var on = Anim.On(context, value == colour, name);
            var centre = new Vector2(area.Right - 16f, area.Center.Y);
            painter.CircleFill(centre, 11f + 6f * on, Painter.WithAlpha(colour, 0.28f), 32);
            painter.CircleFill(centre, 10f, colour, 32);
            painter.Circle(centre, 14f, Vector4.Lerp(hovered ? theme.Ink3 : theme.Line2, theme.Ink, on), 1.4f, 32);
        }
    }
}
