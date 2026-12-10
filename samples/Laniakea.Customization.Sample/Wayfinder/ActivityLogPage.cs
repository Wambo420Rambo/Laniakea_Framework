using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder;

/// <summary>The Activity Log page: the table, its two buttons and the chart, all from one <see cref="ActivityLog"/>.</summary>
public sealed class ActivityLogPage(ActivityLog log, WayfinderLayout layout)
{
    private static readonly TableColumn<Pickup>[] Columns =
    [
        new("Item", pickup => pickup.Item),
        new("Category", pickup => pickup.CategoryText),
        new("Quantity", pickup => pickup.QuantityText) { Width = 110, SortBy = pickup => pickup.Quantity, AlignRight = true },
        new("Time", pickup => pickup.Time) { Width = 120, AlignRight = true },
    ];

    private int _selected = -1;

    public void Draw(Ui ui)
    {
        WayfinderShapes.Sheet(ui, Icon.Layers, "RECENT PICKUPS", DrawTable);
        WayfinderShapes.Sheet(ui, Icon.Bolt, "PICKUPS PER CATEGORY", card => CategoryChart.Draw(card, log));
    }

    private void DrawTable(Ui ui)
    {
        // Laniakea UI's table: it sorts, scrolls and selects, and takes its colours and fonts from the theme.
        ui.Table("pickups", log.Rows, Columns, ref _selected, visibleRows: 8);
        ui.Spacer(4f);

        var line = ui.Next(36f);
        if (layout.Button(ui, line with { W = 190f }, "Add sample pickup")) log.AddSample();
        if (layout.Button(ui, new Rect(line.X + 204f, line.Y, 130f, line.H), "Clear log", danger: true))
        {
            log.Clear();
            _selected = -1;
            LaniakeaMenu.Notify("Log cleared", NoticeKind.Success);
        }
    }
}
