using Laniakea.Rendering;

namespace Laniakea.Lists;

// Drawing one item's own rows with the normal row renderer.
internal sealed partial class ListControl<T>
{
    // The item class is checked by ListOfAttribute: a class with a parameterless constructor.
    private static T New() => (T)Model.Shapes.Create(typeof(T));

    private float DrawRows(ControlContext context, ListEntry entry, Rect bounds, float y)
    {
        var theme = context.Theme;
        var view = _view ??= new Laniakea.Layout.RowView(context.Interaction);
        for (var k = 0; k < entry.Rows.Length; k++)
        {
            var row = entry.Rows[k];
            if (!(row.ShowIf?.IsMet() ?? true)) continue;
            var height = row.Control.Height(theme);
            var area = new Rect(bounds.X + theme.ListIndent, y, bounds.W - theme.ListIndent, height);
            view.Draw(context.Painter, area, row, context.VisibleArea, theme);
            y += height + theme.RowGap;
        }

        return y;
    }

    private Laniakea.Layout.RowView? _view;

    /// <summary>On load or a code change: drop null items and trim the list to <c>Max</c>.</summary>
    public override void Sanitize(ref List<T> value)
    {
        if (value is null) return;
        value.RemoveAll(item => item is null);
        if (_max > 0 && value.Count > _max) value.RemoveRange(_max, value.Count - _max);
    }
}
