using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>Draws <see cref="TextListAttribute"/>: a summary field and a popup to add and remove entries.</summary>
internal sealed class TextListControl(string placeholder, int maxItems, int maxLength) : Control<List<string>>
{
    private const string AddPart = ".add";

    /// <summary>Apply the same list and entry limits to loaded and code-set values.</summary>
    public override void Sanitize(ref List<string> value) => Normalize(ref value);

    private bool Normalize(ref List<string> value)
    {
        if (value is null)
        {
            value = [];
            return true;
        }

        var changed = value.RemoveAll(static item => item is null) != 0;
        if (value.Count > maxItems)
        {
            value.RemoveRange(maxItems, value.Count - maxItems);
            changed = true;
        }
        for (var i = 0; i < value.Count; i++)
        {
            var item = value[i];
            if (item.Length <= maxLength) continue;
            var end = maxLength;
            if (char.IsHighSurrogate(item[end - 1]) && char.IsLowSurrogate(item[end])) end--;
            value[i] = item[..end];
            changed = true;
        }
        return changed;
    }

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref List<string> value)
    {
        var changed = Normalize(ref value);
        var theme = context.Theme;
        var style = theme.Dropdown;
        var painter = context.Painter;
        var field = context.Bounds;

        if (context.Clicked(field, out var hovered))
            context.TogglePopup();
        var open = context.PopupOpen;

        painter.Fill(field, open ? theme.AccentTint : theme.Hover, theme.FrameRadius);
        painter.Border(field, open || hovered ? theme.AccentLine : theme.Line, theme.FrameRadius);
        var chevronRight = theme.ItemInset + style.ChevronSize + 2f;
        var text = new Rect(field.X + theme.ItemInset, field.Y, field.W - theme.ItemInset - chevronRight - 4f, field.H);
        if (value.Count == 0) painter.Text(TextStyle.Body, text, "Empty", theme.Ink3);
        else painter.Literal(TextStyle.Body, text, _summary.Get(new SummaryKey(value, text.W)), theme.Ink);
        var chevron = new Rect(field.Right - chevronRight, field.Center.Y - style.ChevronSize * 0.5f, style.ChevronSize, style.ChevronSize);
        painter.Icon(open ? Icon.ChevronUp : Icon.ChevronDown, chevron, theme.Ink2);

        if (open) changed |= DrawList(context, value);
        if (changed) context.Changed();
    }

    // The list is edited in place, so the cache key is its content (count and a hash), not the list.
    private readonly record struct SummaryKey(int Count, int Hash, float Width)
    {
        public SummaryKey(List<string> items, float width) : this(items.Count, HashOf(items), width) => Items = items;

        public List<string>? Items { get; } = null;

        public bool Equals(SummaryKey other) => Count == other.Count && Hash == other.Hash && Width == other.Width;

        public override int GetHashCode() => HashCode.Combine(Count, Hash, Width);

        private static int HashOf(List<string> items)
        {
            var hash = 17;
            foreach (var item in items) hash = hash * 31 + string.GetHashCode(item ?? "", StringComparison.Ordinal);
            return hash;
        }
    }

    private readonly TextCache<SummaryKey> _summary = new(key => Summary(key.Items!, key.Width));

    // "Empty", "Alice", "Alice, Bob +2" when the rest doesn't fit.
    internal static string Summary(List<string> items, float width)
    {
        if (items.Count == 0) return "Empty";
        // ImGui's unwrapped single-line glyph advances add up. Measure each
        // visible prefix incrementally instead of joining N, N-1, ... strings.
        var separatorWidth = Painter.MeasureLiteral(TextStyle.Body, ", ").X;
        var prefixWidth = 0f;
        var best = 1;
        for (var i = 0; i < items.Count; i++)
        {
            prefixWidth += (i == 0 ? 0f : separatorWidth) + Painter.MeasureLiteral(TextStyle.Body, items[i] ?? "").X;
            if (prefixWidth > width) break;
            var remaining = items.Count - i - 1;
            var suffixWidth = remaining > 0 ? Painter.MeasureLiteral(TextStyle.Body, $" +{remaining}").X : 0f;
            if (prefixWidth + suffixWidth <= width) best = i + 1;
        }

        var summary = string.Join(", ", items.Take(best));
        return best < items.Count ? summary + $" +{items.Count - best}" : summary;
    }

    // One row per entry with a remove button, then "+ Add" (or the box to type into). True if the list changed.
    private bool DrawList(ControlContext context, List<string> items)
    {
        var theme = context.Theme;
        var style = theme.Dropdown;
        var field = context.Bounds;
        var canAdd = items.Count < maxItems;
        var rows = items.Count + (canAdd ? 1 : 0);
        var screen = Rendering.UiScale.ToLayout(ImGuiNET.ImGui.GetIO().DisplaySize);
        var fits = Math.Max(1, (int)((screen.Y - 16f - style.ListPadding * 2f) / style.OptionHeight));
        var area = new Rect(field.X, field.Bottom + style.ListGap, field.W,
            style.ListPadding * 2f + MathF.Max(1, Math.Min(rows, fits)) * style.OptionHeight);
        var changed = false;

        var state = context.PopupInput;
        using var popup = context.Popup(area);
        area = popup.Bounds;
        var body = new Rect(area.X + style.ListPadding, area.Y + style.ListPadding,
            area.W - style.ListPadding * 2f, MathF.Max(0f, area.H - style.ListPadding * 2f));
        if (context.PopupOpenedThisFrame) (state.PopupIndex, state.PopupScroll) = (0, 0f);

        var typing = context.Typing(AddPart);
        var index = state.PopupIndex;
        var scroll = state.PopupScroll;
        if (!typing) PopupList.Navigate(rows, ref index, ref scroll, style.OptionHeight, body.H);
        state.PopupIndex = index;
        PopupList.Wheel(ref scroll, rows, style.OptionHeight, body.H);
        state.PopupScroll = scroll;

        var remove = -1;
        if (!typing && PopupList.Enter() && index >= 0 && index < items.Count) remove = index;
        var startAdd = !typing && PopupList.Enter() && canAdd && index == items.Count;
        var (first, count) = PopupList.Window(body, scroll, style.OptionHeight, Math.Max(1, rows));
        popup.Painter.PushClip(body);

        for (var i = first; i < Math.Min(items.Count, first + count); i++)
        {
            var row = PopupList.Row(body, scroll, style.OptionHeight, 0f, i);
            var cross = new Rect(row.Right - row.H, row.Y, row.H, row.H);
            if (popup.Released(cross, out var crossHovered, ".remove" + i)) remove = i;
            if (popup.Clicked(row with { W = row.W - row.H }, out _, ".row" + i)) state.PopupIndex = i;
            if (index == i) popup.Painter.Fill(row with { W = row.W - row.H }, theme.HoverStrong, style.OptionRadius);
            if (crossHovered) popup.Painter.Fill(cross.Inset(3f), theme.HoverStrong, style.OptionRadius);
            DrawCross(popup.Painter, cross, crossHovered ? theme.Danger : theme.Ink3);
            popup.Painter.Literal(TextStyle.Body, new Rect(row.X + theme.ItemInset, row.Y, row.W - row.H - theme.ItemInset, row.H),
                items[i] ?? "", theme.Ink);
        }

        if (remove >= 0 && remove < items.Count)
        {
            items.RemoveAt(remove);
            changed = true;
        }

        if (canAdd)
        {
            var addIndex = items.Count;
            if (addIndex >= first && addIndex < first + count)
            {
                var row = PopupList.Row(body, scroll, style.OptionHeight, 0f, addIndex);
                if (typing)
                {
                    if (context.TypeBox(row.Inset(2f), out var typed, AddPart, maxLength) && typed.Trim() is { Length: > 0 } entry)
                    {
                        items.Add(entry);
                        changed = true;
                    }
                }
                else
                {
                    if (popup.Clicked(row, out var addHovered, AddPart)) startAdd = true;
                    if (startAdd) context.StartTyping("", AddPart);
                    if (addHovered || index == addIndex) popup.Painter.Fill(row, theme.HoverStrong, style.OptionRadius);
                    var label = placeholder.Length > 0 ? $"+ Add ({placeholder})" : "+ Add";
                    popup.Painter.Text(TextStyle.Body, new Rect(row.X + theme.ItemInset, row.Y, row.W - theme.ItemInset, row.H),
                        label, addHovered ? theme.Accent2 : theme.Ink2);
                }
            }
        }

        popup.Painter.PopClip();
        return changed;
    }

    private static void DrawCross(Painter painter, Rect area, Vector4 colour)
    {
        var c = area.Center;
        const float r = 4f;
        painter.Line(c - new Vector2(r, r), c + new Vector2(r, r), colour, 1.5f);
        painter.Line(c + new Vector2(-r, r), c + new Vector2(r, -r), colour, 1.5f);
    }
}
