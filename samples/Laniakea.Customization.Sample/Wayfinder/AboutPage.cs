using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder;

/// <summary>A title page: one big sign and centred text.</summary>
public static class AboutPage
{
    private static readonly (Icon Icon, string Text)[] Features =
    [
        (Icon.Sliders, "Generated settings"), (Icon.Picture, "Custom page composition"), (Icon.Monitor, "Panels"),
        (Icon.Layers, "Table"), (Icon.Bolt, "Graph"), (Icon.User, "Configs/profiles"),
    ];

    public static void Draw(Ui ui)
    {
        var (theme, painter) = (ui.Theme, ui.Painter);
        var page = ui.Next(590f);
        var centre = new Vector2(page.Center.X, page.Y + 148f);
        Neon.Panel(painter, theme, page.Inset(2f), theme.CardRadius);
        WayfinderShapes.Rose(painter, theme, centre, 108f, heading: 0f);

        painter.TextAt(new Vector2(page.Center.X, page.Y + 278f), "Wayfinder – Complex sample", theme.Ink, 30f, Align.Center, outline: false);
        painter.Text(TextStyle.Caption, new Rect(page.X, page.Y + 322f, page.W, 24f),
            "Offline UI demonstration. All world and pickup data is simulated.", theme.Ink2, Align.Center);

        // Six features in two lines of three, between two rules.
        var grid = new Rect(page.X + 120f, page.Y + 390f, page.W - 240f, 116f);
        painter.Line(grid.Min, grid.Min with { X = grid.Right }, theme.Line2);
        painter.Line(grid.Max with { X = grid.X }, grid.Max, theme.Line2);
        painter.Diamond(new Vector2(grid.Center.X, grid.Y), 6f, theme.Accent);
        for (var i = 0; i < Features.Length; i++)
        {
            var cell = new Rect(grid.X + i % 3 * grid.W / 3f + 14f, grid.Y + 14f + i / 3 * 46f, grid.W / 3f, 42f);
            painter.Icon(Features[i].Icon, new Rect(cell.X, cell.Center.Y - 9f, 18f, 18f), theme.Accent);
            painter.Text(TextStyle.Body, cell with { X = cell.X + 30f }, Features[i].Text, theme.Ink);
        }
    }
}
