using System.Runtime.CompilerServices;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Configs;

internal sealed class ImportPreviewAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute(line, file)
{
    public override Control CreateControl(Type valueType) => new ImportPreviewControl();
}

// Present the exact prepared edits in pages. Values are data and must never
// be handed to the translator (for example a user-entered filename).
internal sealed class ImportPreviewControl : UnboundControl
{
    private const int PageSize = 4;
    private string[]? _items;
    private int _page;

    public override bool Wide => true;
    public override float Height(Theme theme) => 5 * theme.RowHeight;

    internal override void Draw(ControlContext context, MemberBinding? member)
    {
        if (member?.Get() is not string[] items || items.Length == 0) return;
        if (_items != items) (_items, _page) = (items, 0);
        var theme = context.Theme;
        var line = context.Bounds with { H = theme.RowHeight };
        var last = (items.Length - 1) / PageSize;
        if (_page > 0 && ButtonView.Draw(context, line with { W = 32 }, "‹", "prev", ButtonStyle.Plain)) _page--;
        if (_page < last && ButtonView.Draw(context, line with { X = line.Right - 32, W = 32 }, "›", "next", ButtonStyle.Plain)) _page++;
        var title = $"{context.App.Tr("Will change")}  {_page + 1} / {last + 1}";
        context.Painter.Literal(TextStyle.Caption, line, title, theme.Ink, Align.Center);
        for (var i = _page * PageSize; i < Math.Min(items.Length, (_page + 1) * PageSize); i++)
        {
            line = line with { Y = line.Bottom };
            context.Painter.Literal(TextStyle.Caption, line, items[i], theme.Ink2);
            if (line.Intersect(context.VisibleArea).Contains(context.Mouse) &&
                Painter.MeasureLiteral(TextStyle.Caption, items[i]).X > line.W)
                Tooltip.ShowLiteral(items[i]);
        }
    }
}
