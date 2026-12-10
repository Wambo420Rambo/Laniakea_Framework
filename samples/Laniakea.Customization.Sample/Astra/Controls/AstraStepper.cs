using System.Numerics;
using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra.Controls;

/// <summary>
/// Astra's answer to a dropdown, for three options: <c>[AstraStepper("Shield", "Beacon", "Med Kit")] public string Utility</c>.
/// Two arrows step through the options, as in a game's equipment screen.
/// </summary>
public sealed class AstraStepperAttribute(string first, string second, string third, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute(line, file)
{
    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(string));
        return new AstraStepperControl([first, second, third]);
    }
}

public sealed class AstraStepperControl(string[] options) : Control<string>
{
    private const float ArrowWidth = 34f;

    public override void Draw(ControlContext context, ref string value)
    {
        var (theme, painter, bounds) = (context.Theme, context.Painter, context.Bounds);
        var index = Array.IndexOf(options, value);
        painter.Fill(bounds, theme.Surface2, theme.FrameRadius);
        painter.Border(bounds, theme.Line2, theme.FrameRadius);

        if (Arrow(context, bounds with { W = ArrowWidth }, Direction.Left)) index = (index + options.Length - 1) % options.Length;
        if (Arrow(context, bounds with { X = bounds.Right - ArrowWidth, W = ArrowWidth }, Direction.Right)) index = (index + 1) % options.Length;
        if (index >= 0) value = options[index];

        painter.Text(TextStyle.Body, bounds with { H = bounds.H - 5f }, value, theme.Ink, Align.Center);

        // One mark per option shows how many there are and which one this is.
        var mark = bounds.Center.X - (options.Length - 1) * 7f;
        for (var i = 0; i < options.Length; i++)
            painter.Fill(new Rect(mark + i * 14f - 5f, bounds.Bottom - 6f, 10f, 2f), i == index ? theme.Accent : theme.Rail);
    }

    private static bool Arrow(ControlContext context, Rect area, Direction direction)
    {
        var left = direction == Direction.Left;
        var part = left ? "previous" : "next";
        var clicked = context.Clicked(area, out var hovered, part);
        var push = Anim.Hover(context, hovered, part) * (left ? -2f : 2f);
        context.Painter.Chevron(area.Center + new Vector2(push, 0f), 10f, direction, hovered ? context.Theme.Accent : context.Theme.Ink2);
        return clicked;
    }

    // An item that isn't in the list (from an edited file) becomes the first one.
    public override void Sanitize(ref string value)
    {
        if (Array.IndexOf(options, value) < 0) value = options[0];
    }
}
