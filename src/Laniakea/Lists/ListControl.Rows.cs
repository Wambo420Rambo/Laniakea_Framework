using Laniakea.Rendering;

namespace Laniakea.Lists;

// Drawing one item's own rows with the normal row renderer.
internal sealed partial class ListControl<T> : IReservesKeys
{
    private (Key Menu, Key Panic) _reserved;

    /// <summary>The menu and panic keys, passed to the binds (and inner lists) of every item's rows.</summary>
    public void Reserve(Key menu, Key panic)
    {
        lock (_templateGate) _reserved = (menu, panic);
        if (Volatile.Read(ref _template) is { } template) ReserveIn(template.AllRows);
        foreach (var entry in _entries) ReserveIn(entry.Rows);
    }

    private void ReserveIn(IEnumerable<Model.Row> rows)
    {
        if (_reserved is (Key.None, Key.None)) return;
        foreach (var row in rows)
            if (row.Control is IReservesKeys keys) keys.Reserve(_reserved.Menu, _reserved.Panic);
    }

    IReadOnlyList<ListEntry> IListItemSource.ForSearch(Model.Row owner)
    {
        var items = owner.Member!.Get<List<T>>();
        // A search must not repair or mutate the user's collection.
        if (!TrySyncForSearch(items, owner)) return [];
        return _entries;
    }

    private Model.Row? _highlight;
    private long _until;

    // Search can jump to an entry on a page which has never been drawn.
    // Use the newly expanded layout for both the scroll limit and the target.
    public float Reveal(Model.Row target, Theme theme) => MeasureReveal(target, theme) ?? 0f;

    float? IListItemSource.MeasureReveal(Model.Row target, Theme theme) => MeasureReveal(target, theme);

    private float? MeasureReveal(Model.Row target, Theme theme)
    {
        float? offset = null;
        var y = _entries.Count == 0 ? theme.RowHeight * 1.8f : theme.RowHeight;
        foreach (var entry in _entries)
        {
            y += theme.RowHeight;
            if (!entry.Open) continue;
            foreach (var row in entry.Rows)
            {
                if (!row.Visible) continue;
                if (ReferenceEquals(row, target))
                {
                    offset = y;
                    _highlight = row;
                    _until = Environment.TickCount64 + 1600;
                }
                // Calculate each open nested list's height even before its first draw.
                if (row.Control is IListItemSource nested && nested.MeasureReveal(target, theme) is { } inside)
                    offset = y + inside;
                y += row.Control.LayoutHeight(theme, row.Label) + theme.RowGap;
            }
            y += 4f;
        }
        _height = y;
        return offset;
    }

    // The item class is checked by ListOfAttribute: a class with a parameterless constructor.
    private static T New() => (T)Model.Shapes.Create(typeof(T));

    private float DrawRows(ControlContext context, ListEntry entry, Rect bounds, float y)
    {
        var theme = context.Theme;
        var view = _view ??= new Laniakea.Layout.RowView(context.Interaction);
        for (var k = 0; k < entry.Rows.Length; k++)
        {
            var row = entry.Rows[k];
            if (!row.Visible) continue;
            var height = row.Control.LayoutHeight(theme, row.Label);
            var area = new Rect(bounds.X + theme.ListIndent, y, bounds.W - theme.ListIndent, height);
            if (row == _highlight && Environment.TickCount64 < _until)
                context.Painter.Fill(area, Painter.WithAlpha(theme.Accent, 0.18f), theme.FrameRadius);
            view.Draw(context.Painter, area, row, context.VisibleArea, theme);
            y += height + theme.RowGap;
        }

        return y;
    }

    private Laniakea.Layout.RowView? _view;

    /// <summary>
    /// On load, a config, the bridge or a code change: drop null items, trim the list to <c>Max</c>,
    /// and keep every item's own values in range (its sliders, dropdowns, nested lists...).
    /// </summary>
    public override void Sanitize(ref List<T> value)
    {
        if (value is null) return;
        value.RemoveAll(item => item is null);
        if (_max > 0 && value.Count > _max) value.RemoveRange(_max, value.Count - _max);
        if (value.Count == 0) return;

        // The item rows of one template item, bound to each item in turn. Their controls
        // are separate from the drawn entries', so sanitizing never touches what is on screen.
        var rows = Template().AllRows;
        foreach (var item in value)
            foreach (var row in rows)
            {
                if (row.Member is not { IsMethod: false, Problem: null } member || !row.Control.Saved) continue;
                Model.MemberBinding binding;
                try { binding = member.For(item!); }
                catch (InvalidOperationException) { continue; } // a nested settings object is null
                row.Control.Sanitize(binding);
            }
    }

    private Model.MenuModel? _template;
    private readonly object _templateGate = new();

    // Built once: a config code is prepared on the caller's thread while the menu thread may load or Set.
    private Model.MenuModel Template()
    {
        if (Volatile.Read(ref _template) is { } built) return built;
        lock (_templateGate)
        {
            if (_template is { } raced) return raced;
            var template = Model.MenuModel.Build(New()!);
            ReserveIn(template.AllRows); // a loaded bind loses the menu key here
            Volatile.Write(ref _template, template);
            return template;
        }
    }
}
