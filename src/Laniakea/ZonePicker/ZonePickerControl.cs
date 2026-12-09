using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// The zone picker's card content: the picked part as a title, the body
/// model, the list of offered parts and a hint. Built only on the public
/// control API, like any custom control.
/// </summary>
internal sealed class ZonePickerControl(IReadOnlyList<Zone> zones) : Control<Zone>
{
    // Positions inside the bounds, which start at the card's heading line (see Control.FillsCard).
    private const float TitleTop = 17f;
    private const float ModelTop = 56f;
    private const float HintTop = 424f;
    private const float ListGap = 12f;
    private const float RowHeight = 26f;
    private const float RowPitch = 32f;

    /// <summary>The parts offered, head to legs.</summary>
    public IReadOnlyList<Zone> Zones { get; } = zones;

    // Worked out once: the layout of the offered zones, the list rows and their ids.
    private readonly BodyLayout _layout = new(zones);
    private readonly Rect[] _rows = new Rect[zones.Count];
    private readonly string[] _rowIds = Enumerable.Range(0, zones.Count).Select(i => "zone" + i).ToArray();

    public override bool Wide => true;

    public override bool FillsCard => true;

    public override float Height(Theme theme) => 442f;

    // A zone that isn't offered (an old settings file, or a default outside the list) becomes the first one offered.
    public override void Sanitize(ref Zone value)
    {
        if (!_layout.Offers(value)) value = Zones[0];
    }

    public override void Draw(ControlContext context, ref Zone value)
    {
        if (!_layout.Offers(value)) value = Zones[0];
        var theme = context.Theme;
        var painter = context.Painter;
        var bounds = context.Bounds;

        painter.Text(TextStyle.Title, new Rect(bounds.X, bounds.Y + TitleTop, bounds.W, 24f), EnumText<Zone>.Of(value), theme.Ink);

        var model = new Rect(bounds.X, bounds.Y + ModelTop, BodyModel.Width, BodyModel.Height);
        var list = new Rect(model.Right + ListGap, model.Y, bounds.Right - model.Right - ListGap, model.H);
        var listTop = list.Y + (list.H - (Zones.Count * RowPitch - (RowPitch - RowHeight))) * 0.5f;

        // Hover comes from the model's hit test or from a list row; work it out before drawing the model.
        Zone? hover = null;
        Zone? clicked = null;
        var modelClicked = context.Clicked(model, out var modelHovered, "model");
        if (modelHovered)
            hover = _layout.HitTest(context.Mouse - model.Min);
        if (modelClicked && hover is { } hit)
            clicked = hit;

        var rows = _rows;
        for (var i = 0; i < Zones.Count; i++)
        {
            rows[i] = new Rect(list.X, listTop + i * RowPitch, list.W, RowHeight);
            if (context.Clicked(rows[i], out var rowHovered, _rowIds[i])) clicked = Zones[i];
            if (rowHovered) hover = Zones[i];
        }

        BodyModel.Draw(painter, theme, model, _layout, value, hover);
        for (var i = 0; i < Zones.Count; i++)
            DrawZoneRow(painter, theme, rows[i], Zones[i], Zones[i] == value, hover == Zones[i]);

        painter.Text(TextStyle.Caption, new Rect(bounds.X, bounds.Y + HintTop, bounds.W, 20f), "Click a body part or a row", theme.Ink2);

        if (clicked is { } zone) value = zone;
    }

    private static void DrawZoneRow(Painter painter, Theme theme, Rect row, Zone zone, bool selected, bool hovered)
    {
        var hot = hovered && !selected;
        if (selected)
        {
            painter.Fill(row, theme.AccentTint, theme.FrameRadius);
            painter.Border(row, theme.AccentTintStrong, theme.FrameRadius);
            painter.Fill(new Rect(row.X, row.Y + 5f, 2f, row.H - 10f), theme.Accent, 1f);
        }
        else if (hot)
        {
            painter.Fill(row, theme.Surface2, theme.FrameRadius);
        }

        var colour = selected || hot ? theme.Ink : theme.Ink2;
        painter.CircleFill(new Vector2(row.X + 8.5f, row.Center.Y), 2.5f, selected ? theme.Accent : colour, 16);
        painter.Text(TextStyle.Caption, new Rect(row.X + 18f, row.Y, row.W - 22f, row.H), EnumText<Zone>.Of(zone), colour);
    }
}
