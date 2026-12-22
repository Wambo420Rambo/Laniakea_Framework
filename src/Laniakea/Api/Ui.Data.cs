using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea;

// Tables and graphs.
public sealed partial class Ui
{
    private sealed class TableState
    {
        public int SortColumn = -1;
        public bool Descending;
        public float Scroll;
        public int[] Order = [];
        public int SortedAt = -100;
        public int SortedCount = -1;
    }

    private sealed class GraphState
    {
        public readonly TextCache<(float, string, string)> Text = new(key => key.Item1.ToString(key.Item2) + key.Item3);
    }

    /// <summary>
    /// A table of <paramref name="rows"/>: click a title to sort by it (again
    /// to reverse), click a row to select it, scroll with the wheel past
    /// <paramref name="visibleRows"/>. <paramref name="selected"/> is the
    /// index in <paramref name="rows"/> (-1 for none). True when the selection changes.
    /// </summary>
    public bool Table<T>(string id, IReadOnlyList<T> rows, IReadOnlyList<TableColumn<T>> columns, ref int selected, int visibleRows = 8)
    {
        var widget = Get(id, "table");
        var state = widget.State as TableState ?? (TableState)(widget.State = new TableState());
        var t = Theme;
        const float Head = 26f, Line = 24f;
        var shown = Math.Max(1, Math.Min(visibleRows, rows.Count));
        var area = Next(Head + shown * Line);
        Painter.Fill(area, t.Surface2, t.FrameRadius);
        Painter.Border(area, t.Line, t.FrameRadius);

        // Column edges: fixed widths first, the rest shared.
        Span<float> lefts = stackalloc float[columns.Count + 1];
        var fixedWidth = 0f;
        var flexible = 0;
        for (var i = 0; i < columns.Count; i++)
            if (columns[i].Width > 0f) fixedWidth += columns[i].Width; else flexible++;
        var share = flexible > 0 ? MathF.Max(0f, area.W - fixedWidth) / flexible : 0f;
        lefts[0] = area.X;
        for (var i = 0; i < columns.Count; i++) lefts[i + 1] = lefts[i] + (columns[i].Width > 0f ? columns[i].Width : share);

        var context = Context(area, widget, id);
        var mouse = ImGui.GetIO().MousePos;
        var headStrip = new Rect(area.X, area.Y, area.W, Head);
        var headClicked = context.Clicked(headStrip, out var overHead, "head");
        for (var i = 0; i < columns.Count; i++)
        {
            var head = new Rect(lefts[i], area.Y, lefts[i + 1] - lefts[i], Head);
            var hovered = overHead && head.Contains(mouse);
            if (headClicked && hovered)
                (state.SortColumn, state.Descending, state.SortedAt) = (i, state.SortColumn == i && !state.Descending, -100);
            var text = Cell(head, columns[i].AlignRight);
            if (state.SortColumn == i)
            {
                Painter.Chevron(new Vector2(text.Right - 4f, head.Center.Y), 7f, state.Descending ? Direction.Down : Direction.Up, t.Accent2);
                text = text with { W = text.W - 14f };
            }
            Painter.Text(TextStyle.Caption, text, columns[i].Title, hovered ? t.Ink : t.Ink3, columns[i].AlignRight ? Align.Right : Align.Left);
        }
        Painter.Divider(new Vector2(area.X, area.Y + Head), new Vector2(area.Right, area.Y + Head), t.Line);

        Sort(state, rows, columns);
        var body = new Rect(area.X, area.Y + Head, area.W, area.H - Head);
        var maxScroll = MathF.Max(0f, (rows.Count - shown) * Line);
        if (body.Contains(ImGui.GetIO().MousePos) && ImGui.IsWindowHovered() && !_interaction.PopupOpen)
            state.Scroll -= ImGui.GetIO().MouseWheel * Line * 2f;
        state.Scroll = Math.Clamp(state.Scroll, 0f, maxScroll);

        var before = selected;
        var bodyClicked = context.Clicked(body, out var overBody, "body");
        Painter.PushClip(body);
        var first = (int)(state.Scroll / Line);
        for (var r = first; r < Math.Min(rows.Count, first + shown + 1); r++)
        {
            var index = state.Order[r];
            var line = new Rect(area.X, body.Y + r * Line - state.Scroll, area.W, Line);
            var hovered = overBody && line.Contains(mouse);
            if (bodyClicked && hovered) selected = index;
            if (index == selected) Painter.Fill(line, t.AccentTint);
            else if (hovered) Painter.Fill(line, t.Hover);
            for (var i = 0; i < columns.Count; i++)
            {
                var cell = new Rect(lefts[i], line.Y, lefts[i + 1] - lefts[i], Line);
                Painter.Literal(TextStyle.Body, Cell(cell, columns[i].AlignRight), columns[i].Text(rows[index]), t.Ink, columns[i].AlignRight ? Align.Right : Align.Left); // cells are data: not translated
            }
        }
        Painter.PopClip();
        if (maxScroll > 0f)
        {
            var bar = body.H * shown / rows.Count;
            Painter.Fill(new Rect(area.Right - 4f, body.Y + (body.H - bar) * state.Scroll / maxScroll, 3f, bar), t.Rail, 2f);
        }
        return Report(before != selected);
    }

    private static Rect Cell(Rect cell, bool right) => new(cell.X + 10f, cell.Y, cell.W - 20f, cell.H);

    // Sorted again when a title is clicked, the row count changes, or every quarter second (rows can change in place).
    private static void Sort<T>(TableState state, IReadOnlyList<T> rows, IReadOnlyList<TableColumn<T>> columns)
    {
        var frame = ImGui.GetFrameCount();
        if (state.SortedCount == rows.Count && frame - state.SortedAt < 15) return;
        (state.SortedAt, state.SortedCount) = (frame, rows.Count);
        if (state.Order.Length != rows.Count) state.Order = new int[rows.Count];
        for (var i = 0; i < rows.Count; i++) state.Order[i] = i;
        if ((uint)state.SortColumn < (uint)columns.Count) SortBy(state, rows, columns[state.SortColumn]);
    }

    // Apart from Sort: its lambdas would otherwise cost an allocation on every call, sorted or not.
    private static void SortBy<T>(TableState state, IReadOnlyList<T> rows, TableColumn<T> column)
    {
        var key = column.SortBy ?? (row => column.Text(row));
        var sign = state.Descending ? -1 : 1;
        Array.Sort(state.Order, (a, b) =>
        {
            var x = key(rows[a]);
            var y = key(rows[b]);
            var order = x is null ? (y is null ? 0 : -1) : y is null ? 1 : x.CompareTo(y);
            return order != 0 ? order * sign : a.CompareTo(b);
        });
    }

    /// <summary>A line graph of <paramref name="values"/> (oldest left), with the newest value at the top right. Give two same-label graphs different <paramref name="id"/>s.</summary>
    public void Graph(string label, History values, float min = float.NaN, float max = float.NaN, float height = 60f, string format = "0", string suffix = "", string? id = null)
    {
        Span<float> buffer = values.Capacity <= 1024 ? stackalloc float[values.Capacity] : new float[values.Capacity];
        Graph(label, buffer[..values.CopyTo(buffer)], min, max, height, format, suffix, id);
    }

    /// <summary>A line graph of <paramref name="values"/>. Min and max default to the values' own.</summary>
    public void Graph(string label, ReadOnlySpan<float> values, float min = float.NaN, float max = float.NaN, float height = 60f, string format = "0", string suffix = "", string? id = null)
    {
        var t = Theme;
        var widget = Get(id ?? label, "graph");
        var state = widget.State as GraphState ?? (GraphState)(widget.State = new GraphState());
        var area = Next(height + 20f);
        Painter.Text(TextStyle.Caption, new Rect(area.X, area.Y, area.W, 18f), label, t.Ink2);
        if (values.Length > 0)
            Painter.Literal(TextStyle.Caption, new Rect(area.X, area.Y, area.W, 18f), state.Text.Get((values[^1], format, suffix)), t.Ink, Align.Right);
        var box = new Rect(area.X, area.Y + 20f, area.W, height);
        Painter.Fill(box, t.Surface2, t.FrameRadius);
        Painter.Border(box, t.Line, t.FrameRadius);
        if (values.Length < 2) return;

        var (low, high) = (min, max);
        if (float.IsNaN(low) || float.IsNaN(high))
        {
            var (a, b) = (float.MaxValue, float.MinValue);
            foreach (var v in values) (a, b) = (MathF.Min(a, v), MathF.Max(b, v));
            if (float.IsNaN(low)) low = a;
            if (float.IsNaN(high)) high = b;
        }
        if (high - low < 1e-6f) (low, high) = (low - 1f, high + 1f);

        var inner = box.Inset(4f);
        var step = inner.W / (values.Length - 1);
        var last = Point(inner, step, 0, values[0], low, high);
        for (var i = 1; i < values.Length; i++)
        {
            var next = Point(inner, step, i, values[i], low, high);
            Painter.Line(last, next, t.Accent, 1.5f);
            last = next;
        }
        Painter.CircleFill(last, 2.5f, t.Accent2);
    }

    // Worked out in double: at 1e8 a float ±1 changes nothing (0/0), and ±3e38 overflows. A flat or unreadable span draws mid-height.
    private static Vector2 Point(Rect inner, float step, int i, float value, float low, float high)
    {
        var span = (double)high - low;
        var ratio = span > 0d ? ((double)value - low) / span : 0.5d;
        if (!double.IsFinite(ratio)) ratio = 0.5d;
        return new Vector2(inner.X + i * step, inner.Bottom - (float)Math.Clamp(ratio, 0d, 1d) * inner.H);
    }
}
