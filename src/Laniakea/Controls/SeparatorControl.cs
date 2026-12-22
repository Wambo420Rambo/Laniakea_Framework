using System.Numerics;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>Draws <see cref="SeparatorAttribute"/>: a thin line, or a small heading with a line after it.</summary>
internal sealed class SeparatorControl(string title) : UnboundControl
{
    private string? _text;

    public override bool Wide => true;

    public override float Height(Theme theme) => title.Length > 0 ? theme.RowHeight * 0.75f : theme.RowGap;

    internal override void Draw(ControlContext context, MemberBinding? member)
    {
        var theme = context.Theme;
        var box = context.Bounds;
        var y = MathF.Round(box.Center.Y) + 0.5f;
        var x = box.X;
        if (title.Length > 0)
        {
            var text = context.App.Heading(title, _text ??= title.ToUpperInvariant());
            context.Painter.Literal(TextStyle.Caption, box, text, theme.Ink3);
            x += Painter.MeasureLiteral(TextStyle.Caption, text).X + theme.ItemInset;
        }
        if (x < box.Right)
            context.Painter.Divider(new Vector2(x, y), new Vector2(box.Right, y), theme.Line);
    }
}
