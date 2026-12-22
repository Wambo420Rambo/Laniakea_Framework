using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// Multi-select dropdown for a <c>[Flags]</c> enum: the field lists what is on
/// ("Name, Weapon +2"), the popup has an "All" row and a check box per flag,
/// and stays open while you tick. Click the field again (or outside) to close it.
/// </summary>
internal sealed class FlagsDropdownControl<TEnum>(IReadOnlyList<string> options) : Control<TEnum>
{
    private static readonly ulong[] Bits = DropdownAttribute.FlagValues(typeof(TEnum)).Select(value => EnumBits<TEnum>.Of((TEnum)value)).ToArray();
    private static readonly ulong AllBits = Bits.Aggregate(0UL, (all, bit) => all | bit);

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref TEnum value)
    {
        var theme = context.Theme;
        var style = theme.Dropdown;
        var painter = context.Painter;
        var field = context.Bounds;
        var bits = EnumBits<TEnum>.Of(value);

        if (context.Clicked(field, out var hovered))
            context.TogglePopup();
        var open = context.PopupOpen;

        painter.Fill(field, open ? theme.AccentTint : theme.Hover, theme.FrameRadius);
        painter.Border(field, open || hovered ? theme.AccentLine : theme.Line, theme.FrameRadius);

        var chevronRight = theme.ItemInset + style.ChevronSize + 2f;
        var text = new Rect(field.X + theme.ItemInset, field.Y, field.W - theme.ItemInset - chevronRight - 4f, field.H);
        var summary = (_summary ??= new TextCache<(ulong, float)>(key => Summary(key.Item1, key.Item2))).Get((bits, text.W));
        painter.Text(TextStyle.Body, text, summary, bits == 0 ? theme.Ink3 : theme.Ink);
        var chevron = new Rect(field.Right - chevronRight, field.Center.Y - style.ChevronSize * 0.5f, style.ChevronSize, style.ChevronSize);
        painter.Icon(open ? Icon.ChevronUp : Icon.ChevronDown, chevron, theme.Ink2);

        if (open && DrawList(context, ref bits))
            value = (TEnum)Enum.ToObject(typeof(TEnum), bits);
    }

    // "None", "Name", "Name, Weapon", or "Name, Weapon +2" when the rest doesn't fit.
    private TextCache<(ulong, float)>? _summary;

    private string Summary(ulong bits, float width)
    {
        var on = Enumerable.Range(0, Bits.Length).Where(i => (bits & Bits[i]) != 0).Select(i => options[i]).ToList();
        if (on.Count == 0) return "None";
        if (on.Count == Bits.Length && on.Count > 2) return "All";

        for (var shown = on.Count; shown >= 1; shown--)
        {
            var text = string.Join(", ", on.Take(shown)) + (shown < on.Count ? $" +{on.Count - shown}" : "");
            if (shown == 1 || Painter.Measure(TextStyle.Body, text).X <= width) return text;
        }
        return on[0];
    }

    private bool DrawList(ControlContext context, ref ulong bits)
    {
        var theme = context.Theme;
        var style = theme.Dropdown;
        var field = context.Bounds;
        var rows = Bits.Length + 1; // "All", then one row per flag
        var screen = Rendering.UiScale.ToLayout(ImGuiNET.ImGui.GetIO().DisplaySize);
        var fits = Math.Max(1, (int)((screen.Y - 16f - style.ListPadding * 2f) / style.OptionHeight));
        var area = new Rect(field.X, field.Bottom + style.ListGap, field.W,
            style.ListPadding * 2f + Math.Min(rows, fits) * style.OptionHeight);
        var changed = false;

        var state = context.PopupInput;
        using var popup = context.Popup(area);
        area = popup.Bounds;
        var body = new Rect(area.X + style.ListPadding, area.Y + style.ListPadding,
            area.W - style.ListPadding * 2f, MathF.Max(0f, area.H - style.ListPadding * 2f));
        if (context.PopupOpenedThisFrame) (state.PopupIndex, state.PopupScroll) = (0, 0f);

        var enter = -1;
        var index = state.PopupIndex;
        var scroll = state.PopupScroll;
        PopupList.Navigate(rows, ref index, ref scroll, style.OptionHeight, body.H); // Up/Down moves the highlight
        state.PopupIndex = index;
        PopupList.Wheel(ref scroll, rows, style.OptionHeight, body.H);
        state.PopupScroll = scroll;
        if (PopupList.Enter()) enter = index;

        var (first, count) = PopupList.Window(body, scroll, style.OptionHeight, rows);
        popup.Painter.PushClip(body);

        // "All" ticks every flag, or clears them when all are already on.
        var all = (bits & AllBits) == AllBits;
        var allRow = PopupList.Row(body, scroll, style.OptionHeight, 0f, 0);
        var allHovered = false;
        if (first == 0 && count > 0)
        {
            if (popup.Clicked(allRow, out allHovered, "all")) enter = 0;
            DrawOption(popup.Painter, theme, allRow, "All", all, allHovered || index == 0);
            var line = allRow.Bottom - 0.5f;
            popup.Painter.Divider(new(body.X, line), new(body.Right, line), theme.Line);
        }

        for (var i = 0; i < Bits.Length; i++)
        {
            var row = i + 1;
            if (row < first || row >= first + count) continue;
            var option = PopupList.Row(body, scroll, style.OptionHeight, 0f, row);
            var hovered = false;
            if (popup.Clicked(option, out hovered, NumberText.Of(i))) enter = row;
            DrawOption(popup.Painter, theme, option, options[i], (bits & Bits[i]) != 0, hovered || index == row);
        }

        popup.Painter.PopClip();
        if (enter == 0) bits = all ? bits & ~AllBits : bits | AllBits;
        else if (enter > 0) bits ^= Bits[enter - 1];
        if (enter >= 0) changed = true;
        return changed;
    }

    private static void DrawOption(Painter painter, Theme theme, Rect option, string text, bool on, bool hovered)
    {
        if (hovered) painter.Fill(option, theme.HoverStrong, theme.Dropdown.OptionRadius);
        var box = new Rect(option.X + theme.ItemInset, option.Center.Y - 7f, 14f, 14f);
        painter.Fill(box, on ? theme.Accent : theme.Surface3, 3f);
        painter.Border(box, on ? theme.Accent2Line : theme.Line2, 3f);
        if (on) DrawTick(painter, box, theme);
        var label = new Rect(box.Right + theme.ItemInset, option.Y, option.Right - box.Right - theme.ItemInset * 2f, option.H);
        painter.Text(TextStyle.Body, label, text, on ? theme.Ink : theme.Ink2);
    }

    private static void DrawTick(Painter painter, Rect box, Theme theme) => painter.Polyline(
    [
        new(box.X + 3.5f, box.Center.Y + 0.5f),
        new(box.X + 6f, box.Bottom - 4f),
        new(box.Right - 3.5f, box.Y + 4f),
    ], theme.Ink, 1.6f);
}
