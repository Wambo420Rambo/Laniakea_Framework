using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Lists;

/// <summary>A control whose item objects have rows of their own (the <c>[ListOf]</c> editor).</summary>
internal interface IListItemSource
{
    /// <summary>The current item rows, rebuilt only when the list changes.</summary>
    IReadOnlyList<Laniakea.Model.Row> ItemRows { get; }
    IReadOnlyList<ListEntry> ForSearch(Model.MemberBinding member);
    float Reveal(Model.Row target, Theme theme);
}

/// <summary>
/// The editor behind <see cref="ListOfAttribute"/>: a title line with Add,
/// then one line per item (drag handle, title, open arrow, remove) and, when
/// open, the item's own rows. Allocates only when the list changes.
/// </summary>
internal sealed partial class ListControl<T> : Control<List<T>>, IListItemSource
{
    private const float Grip = 16f;
    private const float AddWidth = 64f;

    private readonly string? _titleFrom;
    private readonly int _max;
    private readonly Dictionary<object, ListEntry> _byItem = new(ReferenceEqualityComparer.Instance);
    private readonly List<ListEntry> _entries = [];
    private readonly Func<float, int, int> _dragTarget;
    private int _serial;
    private float _height;
    private float _line;
    private bool _openNew; // an item the user just added opens; loaded ones start closed

    public ListControl(string? titleFrom, int max)
    {
        if (titleFrom is not null && Model.Shapes.Find(typeof(T), titleFrom,
                m => m.Kind != Model.MemberKind.Method && m.IsPublic && !m.IsStatic && m.ValueType == typeof(string)) is null)
            throw new NotSupportedException($"TitleFrom = \"{titleFrom}\", but {typeof(T).Name} has no public string member called {titleFrom}");
        _titleFrom = titleFrom;
        _max = max;
        _dragTarget = DragTarget;
        _ = Model.MenuModel.Build(New()!); // mistakes in the item class show at start-up, not on first open
    }

    /// <summary>Opens every item's editor (for tests).</summary>
    internal void OpenAll()
    {
        foreach (var entry in _entries) entry.Open = true;
    }

    private readonly List<Laniakea.Model.Row> _itemRows = [];

    /// <summary>Every item row currently built, so the menu can track its binds, hotkeys and changes.</summary>
    public IReadOnlyList<Laniakea.Model.Row> ItemRows => _itemRows;

    public override bool Wide => true;

    public override float Height(Theme theme) => _height > 0f ? _height : theme.RowHeight * 1.6f;

    public override void Draw(ControlContext context, ref List<T> value)
    {
        var theme = context.Theme;
        var painter = context.Painter;
        var bounds = context.Bounds;
        var line = _line = theme.RowHeight;
        var changed = false;

        var full = _max > 0 && value is not null && value.Count >= _max;
        painter.Text(TextStyle.Body, new Rect(bounds.X, bounds.Y, bounds.W - AddWidth - 8f, line), context.Label, theme.Ink);
        var add = new Rect(bounds.Right - AddWidth, bounds.Y + 5f, AddWidth, line - 10f);
        if (!full && ButtonView.Draw(context, add, "Add", "add", ButtonStyle.Plain))
        {
            value ??= [];
            value.Add(New());
            _openNew = true;
            changed = true;
        }

        if (Sync(value)) changed = true; // a null item was replaced: report it so it is saved
        var y = bounds.Y + line;
        if (_entries.Count == 0)
        {
            painter.Text(TextStyle.Caption, new Rect(bounds.X + theme.ListIndent, y, bounds.W - theme.ListIndent, line * 0.8f), "Empty", theme.Ink3);
            y += line * 0.8f;
        }

        int remove = -1, move = -1, to = -1;
        for (var i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            var head = new Rect(bounds.X, y, bounds.W, line - 4f);
            entry.Top = y;
            if (!entry.Open && (head.Bottom < context.VisibleArea.Y || head.Y > context.VisibleArea.Bottom))
            { y += line; continue; }
            DrawHead(context, entry, head, i, _dragTarget, out var removed, out var dragTo);
            if (removed) remove = i;
            if (dragTo != i) (move, to) = (i, dragTo);
            y += line;
            if (!entry.Open) continue;
            y = DrawRows(context, entry, bounds, y) + 4f;
        }

        if (remove >= 0 && value is not null)
        {
            value.RemoveAt(remove);
            changed = true;
        }
        else if (move >= 0 && value is not null)
        {
            (value[move], value[to]) = (value[to], value[move]);
            (_entries[move], _entries[to]) = (_entries[to], _entries[move]);
            (_entries[move].Fallback, _entries[to].Fallback) = (_entries[to].Fallback, _entries[move].Fallback);
            changed = true;
        }

        _height = y - bounds.Y;
        if (changed) context.Changed();
    }

    // The item's line. Returns where a drag wants it to go (its own index when not dragged).
    private static void DrawHead(ControlContext context, ListEntry entry, Rect head, int index, Func<float, int, int> dragTarget,
        out bool removed, out int dragTo)
    {
        var theme = context.Theme;
        var painter = context.Painter;
        painter.Fill(head, theme.Hover, theme.FrameRadius);

        // Drag handle: three short lines.
        var grip = new Rect(head.X, head.Y, Grip + 6f, head.H);
        dragTo = index;
        var held = context.Held(grip, out var gripHovered, entry.Grip);
        if (gripHovered || held) Interact.HandCursor();
        var ink = held ? theme.Accent : gripHovered ? theme.Ink : theme.Ink3;
        for (var k = -1; k <= 1; k++)
        {
            var gy = head.Center.Y + k * 4f;
            painter.Line(new Vector2(head.X + 6f, gy), new Vector2(head.X + Grip, gy), ink, 1.5f);
        }
        if (held) dragTo = dragTarget(context.Mouse.Y, index);

        // Remove: an x at the right end.
        var x = new Rect(head.Right - head.H, head.Y, head.H, head.H);
        removed = context.Released(x, out var xHovered, entry.Remove);
        var xInk = xHovered ? theme.Danger : theme.Ink3;
        var c = x.Center;
        painter.Line(c - new Vector2(4f, 4f), c + new Vector2(4f, 4f), xInk, 1.5f);
        painter.Line(c + new Vector2(-4f, 4f), c + new Vector2(4f, -4f), xInk, 1.5f);

        // The rest of the line opens and closes the item.
        var open = new Rect(grip.Right, head.Y, x.X - grip.Right, head.H);
        if (context.Clicked(open, out var openHovered, entry.Toggle)) entry.Open = !entry.Open;
        var title = entry.Title?.Get<string>() is { Length: > 0 } text ? text : entry.Fallback;
        painter.Literal(TextStyle.Body, new Rect(open.X + 4f, head.Y, open.W - 30f, head.H), title, openHovered ? theme.Ink : theme.Ink2);
        var chevron = new Rect(open.Right - 22f, head.Center.Y - 7f, 14f, 14f);
        painter.Icon(entry.Open ? Icon.ChevronUp : Icon.ChevronDown, chevron, theme.Ink3);
    }

    // Swaps with a neighbour once the mouse passes the middle of its line.
    private int DragTarget(float mouseY, int index)
    {
        var half = _line * 0.5f;
        if (index > 0 && mouseY < _entries[index - 1].Top + half) return index - 1;
        if (index < _entries.Count - 1 && mouseY > _entries[index + 1].Top + half) return index + 1;
        return index;
    }


    // Check list order and nulls in the same pass on steady search frames.
    // If even one entry is null, only the normal drawing path may repair it.
    private bool TrySyncForSearch(List<T>? list)
    {
        var count = list?.Count ?? 0;
        var same = count == _entries.Count;
        for (var i = 0; i < count; i++)
        {
            var item = list![i];
            if (item is null) return false;
            if (same && !ReferenceEquals(_entries[i].Item, item)) same = false;
        }
        if (!same) Sync(list);
        return true;
    }

    // Matches the entries to the list; builds rows only for new items. Returns true if a null item was replaced.
    private bool Sync(List<T>? list)
    {
        var count = list?.Count ?? 0;
        var same = count == _entries.Count;
        for (var i = 0; same && i < count; i++) same = ReferenceEquals(_entries[i].Item, list![i]);
        if (same) return false;

        var replaced = false;
        var kept = new Dictionary<object, ListEntry>(ReferenceEqualityComparer.Instance);
        _entries.Clear();
        for (var i = 0; i < count; i++)
        {
            if (list![i] is null) { list[i] = New(); replaced = true; }
            var item = (object)list[i]!;
            if (!_byItem.TryGetValue(item, out var entry)) entry = new ListEntry(item, _serial++, _titleFrom) { Open = _openNew };
            entry.Fallback = $"Item {i + 1}";
            kept[item] = entry;
            _entries.Add(entry);
        }

        _byItem.Clear();
        foreach (var (item, entry) in kept) _byItem[item] = entry;
        _itemRows.Clear();
        foreach (var entry in _entries)
            foreach (var row in entry.Rows)
                _itemRows.Add(row);
        _openNew = false;
        return replaced;
    }
}
