using System.Text.Json.Nodes;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// Dropdown for an <c>int</c> index into a list of options. Saved as the
/// option's text, so reordering or adding options keeps what the user picked;
/// a number (the old format) still loads.
/// </summary>
internal sealed class DropdownControl(IReadOnlyList<string> options) : Control<int>
{
    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref int value) => DropdownView.Draw(context, options, ref value);

    /// <summary>An index that no option uses goes back to the first option (or -1 with no options).</summary>
    public override void Sanitize(ref int value)
    {
        if (value >= 0 && value < options.Count) return;
        value = options.Count > 0 ? 0 : -1;
    }

    /// <inheritdoc/>
    public override JsonNode? ToJson(int value) =>
        value >= 0 && value < options.Count ? JsonValue.Create(options[value]) : JsonValue.Create(value);

    /// <inheritdoc/>
    public override bool FromJson(JsonNode json, ref int value)
    {
        if (json is not JsonValue item) return false;
        if (item.TryGetValue<string>(out var text))
        {
            for (var i = 0; i < options.Count; i++)
                if (string.Equals(options[i], text, StringComparison.OrdinalIgnoreCase))
                {
                    value = i;
                    return true;
                }
            return false; // an option that no longer exists: keep the default
        }

        if (!item.TryGetValue<int>(out var index) || index < 0 || index >= options.Count) return false;
        value = index;
        return true;
    }
}

/// <summary>Dropdown for an enum: one option per enum value, in declaration order.</summary>
internal sealed class EnumDropdownControl<TEnum>(IReadOnlyList<string> options) : Control<TEnum>
{
    private static readonly TEnum[] Values = [.. DropdownAttribute.EnumValues(typeof(TEnum)).Cast<TEnum>()];

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref TEnum value)
    {
        var current = value;
        var index = -1;
        for (var i = 0; i < Values.Length; i++)
            if (EqualityComparer<TEnum>.Default.Equals(Values[i], current)) { index = i; break; }
        DropdownView.Draw(context, options, ref index);
        if (index >= 0) value = Values[index];
    }

    /// <summary>A value that no defined enum member matches goes back to the first option.</summary>
    public override void Sanitize(ref TEnum value)
    {
        foreach (var option in Values)
            if (EqualityComparer<TEnum>.Default.Equals(option, value)) return;
        if (Values.Length > 0) value = Values[0];
    }
}

/// <summary>
/// The dropdown drawing shared by the int and enum controls (reference
/// <c>DrawSelect</c> + the target-mode popup): a field with the current
/// option and a chevron; clicking it opens the list below it.
/// </summary>
public static class DropdownView
{
    /// <summary>Draws Laniakea UI's dropdown for <paramref name="options"/> in the context's bounds; <paramref name="selected"/> is the chosen index.</summary>
    public static void Draw(ControlContext context, IReadOnlyList<string> options, ref int selected)
    {
        var theme = context.Theme;
        var style = theme.Dropdown;
        var painter = context.Painter;
        var field = context.Bounds;

        if (context.Clicked(field, out var hovered))
            context.TogglePopup();
        var open = context.PopupOpen;

        painter.Fill(field, open ? theme.AccentTint : theme.Hover, theme.FrameRadius);
        painter.Border(field, open || hovered ? theme.AccentLine : theme.Line, theme.FrameRadius);

        var label = selected >= 0 && selected < options.Count ? options[selected] : "";
        var chevronRight = theme.ItemInset + style.ChevronSize + 2f;
        painter.Text(TextStyle.Body, new Rect(field.X + theme.ItemInset, field.Y, field.W - theme.ItemInset - chevronRight - 4f, field.H),
            label, theme.Ink);
        var chevron = new Rect(field.Right - chevronRight, field.Center.Y - style.ChevronSize * 0.5f, style.ChevronSize, style.ChevronSize);
        painter.Icon(open ? Icon.ChevronUp : Icon.ChevronDown, chevron, theme.Ink2);

        if (open)
            DrawList(context, options, ref selected);
    }

    private static void DrawList(ControlContext context, IReadOnlyList<string> options, ref int selected)
    {
        var theme = context.Theme;
        var style = theme.Dropdown;
        var field = context.Bounds;
        var screen = Rendering.UiScale.ToLayout(ImGuiNET.ImGui.GetIO().DisplaySize);
        var fits = Math.Max(1, (int)((screen.Y - 16f - style.ListPadding * 2f) / style.OptionHeight));
        var shown = Math.Min(options.Count, fits);
        var height = style.ListPadding * 2f + shown * style.OptionHeight;
        var area = new Rect(field.X, field.Bottom + style.ListGap, field.W, height);

        var state = context.PopupInput;
        using var popup = context.Popup(area);
        area = popup.Bounds;
        var body = new Rect(area.X + style.ListPadding, area.Y + style.ListPadding, area.W - style.ListPadding * 2f,
            MathF.Max(0f, area.H - style.ListPadding * 2f));
        if (context.PopupOpenedThisFrame)
        {
            state.PopupIndex = Math.Clamp(selected, 0, Math.Max(0, options.Count - 1));
            state.PopupScroll = Math.Clamp(state.PopupIndex * style.OptionHeight, 0f, MathF.Max(0f, options.Count * style.OptionHeight - body.H));
        }

        var index = state.PopupIndex;
        var scroll = state.PopupScroll;
        if (PopupList.Navigate(options.Count, ref index, ref scroll, style.OptionHeight, body.H))
            selected = index;
        state.PopupIndex = index;
        PopupList.Wheel(ref scroll, options.Count, style.OptionHeight, body.H);
        state.PopupScroll = scroll;

        var (first, count) = PopupList.Window(body, scroll, style.OptionHeight, options.Count);
        popup.Painter.PushClip(body);
        for (var i = first; i < first + count; i++)
        {
            var option = PopupList.Row(body, scroll, style.OptionHeight, 0f, i);
            var clicked = popup.Clicked(option, out var hovered, NumberText.Of(i));
            var isSelected = i == selected;
            var isHot = i == state.PopupIndex;

            if (hovered || isHot) popup.Painter.Fill(option, theme.HoverStrong, style.OptionRadius);
            if (isSelected) popup.Painter.Fill(option, theme.AccentTint, style.OptionRadius);
            popup.Painter.Text(TextStyle.Body, option with { X = option.X + theme.ItemInset, W = option.W - theme.ItemInset * 2f },
                options[i], isSelected ? theme.Ink : theme.Ink2);

            if (!clicked) continue;
            selected = i;
            popup.Close();
        }

        popup.Painter.PopClip();
        if (PopupList.Enter() && index >= 0 && index < options.Count)
        {
            selected = index;
            popup.Close();
        }
    }
}
