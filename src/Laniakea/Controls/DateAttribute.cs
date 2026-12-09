using System.Globalization;
using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// A date field for a <c>DateOnly</c> or <c>DateTime</c> that opens a month
/// calendar. On a <c>DateTime</c> the time of day is kept.
/// <code>[Date] public DateOnly Expires = new(2027, 1, 1);</code>
/// </summary>
public sealed class DateAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(DateOnly), typeof(DateTime));
        return valueType == typeof(DateOnly) ? new DateControl() : new DateTimeControl();
    }
}

/// <summary>Draws <see cref="DateAttribute"/>: the date, and a calendar popup with ‹ › for the month.</summary>
internal sealed class DateControl : Control<DateOnly>
{
    private const float Cell = 28f;
    private const float Pad = 10f;
    private static readonly string[] Days = ["Mo", "Tu", "We", "Th", "Fr", "Sa", "Su"];
    private static readonly string[] DayNames = Enumerable.Range(0, 32).Select(d => d.ToString(CultureInfo.InvariantCulture)).ToArray();
    private DateOnly _month;
    private readonly TextCache<DateOnly> _text = new(date => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture));

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref DateOnly value)
    {
        var t = context.Theme;
        var field = context.Bounds;
        if (context.Clicked(field, out var hovered))
        {
            context.TogglePopup();
            _month = new DateOnly(value.Year, value.Month, 1);
        }
        var open = context.PopupOpen;
        context.Painter.Fill(field, open ? t.AccentTint : t.Hover, t.FrameRadius);
        context.Painter.Border(field, open || hovered ? t.AccentLine : t.Line, t.FrameRadius);
        var inner = new Rect(field.X + t.ItemInset, field.Y, field.W - t.ItemInset * 2f, field.H);
        context.Painter.Text(TextStyle.Body, inner, _text.Get(value), t.Ink);
        context.Painter.Icon(Icon.ChevronDown, new Rect(field.Right - 24f, field.Center.Y - 7f, 14f, 14f), t.Ink3);
        if (!open) return;

        var area = new Rect(field.Right - (Cell * 7f + Pad * 2f), field.Bottom + 4f, Cell * 7f + Pad * 2f, Pad + 26f + 20f + Cell * 6f + Pad);
        using var popup = context.Popup(area);
        if (Calendar(popup, ref _month, value) is { } picked)
        {
            value = picked;
            popup.Close();
        }
    }

    // The month grid; the day clicked, if any.
    private static DateOnly? Calendar(PopupContext popup, ref DateOnly month, DateOnly value)
    {
        var t = popup.Theme;
        var p = popup.Painter;
        var b = popup.Bounds;
        var x = b.X + Pad;
        var head = new Rect(x, b.Y + Pad, Cell * 7f, 26f);
        p.Text(TextStyle.Body, head, month.ToString("MMMM yyyy", CultureInfo.InvariantCulture), t.Ink, Align.Center);
        if (Arrow(popup, head with { W = 26f }, Direction.Left, "prev")) month = month.AddMonths(-1);
        if (Arrow(popup, head with { X = head.Right - 26f, W = 26f }, Direction.Right, "next")) month = month.AddMonths(1);

        var top = head.Bottom;
        for (var d = 0; d < 7; d++)
            p.Text(TextStyle.Caption, new Rect(x + d * Cell, top, Cell, 20f), Days[d], t.Ink3, Align.Center);
        top += 20f;

        var first = ((int)month.DayOfWeek + 6) % 7; // Monday first
        var count = DateTime.DaysInMonth(month.Year, month.Month);
        var today = DateOnly.FromDateTime(DateTime.Today);
        DateOnly? picked = null;
        var grid = new Rect(x, top, Cell * 7f, Cell * 6f);
        var gridClicked = popup.Clicked(grid, out var overGrid, "grid");
        for (var day = 1; day <= count; day++)
        {
            var slot = first + day - 1;
            var cell = new Rect(x + slot % 7 * Cell, top + slot / 7 * Cell, Cell, Cell);
            var date = new DateOnly(month.Year, month.Month, day);
            var hovered = overGrid && cell.Contains(popup.Mouse);
            var clicked = gridClicked && hovered;
            var chosen = date == value;
            if (chosen || hovered) p.Fill(cell.Inset(2f), chosen ? t.AccentTintStrong : t.HoverStrong, t.BadgeRadius);
            if (date == today && !chosen) p.Border(cell.Inset(2f), t.AccentLine, t.BadgeRadius);
            if (chosen) p.Border(cell.Inset(2f), t.AccentLine, t.BadgeRadius);
            p.Text(TextStyle.Caption, cell, DayNames[day], chosen ? t.Ink : t.Ink2, Align.Center);
            if (clicked) picked = date;
        }
        return picked;
    }

    private static bool Arrow(PopupContext popup, Rect area, Direction way, string part)
    {
        var t = popup.Theme;
        var clicked = popup.Clicked(area, out var hovered, part);
        if (hovered) popup.Painter.Fill(area, t.HoverStrong, t.BadgeRadius);
        popup.Painter.Chevron(area.Center, 8f, way, hovered ? t.Ink : t.Ink2);
        return clicked;
    }
}

/// <summary>Draws <see cref="DateAttribute"/> for a <c>DateTime</c>: picks the day, keeps the time of day.</summary>
internal sealed class DateTimeControl : Control<DateTime>
{
    private readonly DateControl _date = new();

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref DateTime value)
    {
        var date = DateOnly.FromDateTime(value);
        var before = date;
        _date.Draw(context, ref date);
        if (date != before) value = date.ToDateTime(TimeOnly.FromDateTime(value), value.Kind);
    }
}
