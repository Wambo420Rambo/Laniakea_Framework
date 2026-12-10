using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder;

/// <summary>
/// One column per category: its sign, the count, and a bar to compare them by. <c>ui.Graph</c> draws a
/// line over time, which would be wrong for three unrelated counts, so this uses the painter.
/// </summary>
public static class CategoryChart
{
    private const float ChartHeight = 184f;

    private static readonly PickupCategory[] Categories = Enum.GetValues<PickupCategory>();

    public static void Draw(Ui ui, ActivityLog log)
    {
        var (theme, painter) = (ui.Theme, ui.Painter);
        var highest = 1; // an empty log divides by 1 and draws empty bars
        foreach (var category in Categories) highest = Math.Max(highest, log.CountOf(category));

        var line = ui.Next(ChartHeight);
        var width = (line.W - 2f * 32f) / Categories.Length;
        for (var i = 0; i < Categories.Length; i++)
        {
            var category = Categories[i];
            var count = log.CountOf(category);
            var column = new Rect(line.X + i * (width + 32f), line.Y, width, line.H);
            DrawSign(painter, theme, new Vector2(column.X + 34f, column.Y + 58f), category);
            painter.TextAt(new Vector2(column.X + 84f, column.Y + 22f), count.ToString(), theme.Ink, 38f, outline: false);
            painter.Text(TextStyle.Caption, new Rect(column.X + 84f, column.Y + 70f, width - 84f, 20f), ActivityLog.NameOf(category), theme.Ink2);

            var bar = new Rect(column.X, column.Bottom - 34f, width, 10f);
            var filled = bar.W * Anim.Toward("wayfinder.chart." + i, (float)count / highest);
            painter.Fill(bar, theme.Rail, 5f);
            if (filled < 1f) continue;
            Neon.Glow(painter, bar with { W = filled }, theme.Accent, 5f, 0.8f, 5);
            painter.Fill(bar with { W = filled }, theme.Accent, 5f);
        }
    }

    // Ore, a leaf and a seal, each on the same disc.
    private static void DrawSign(Painter painter, Theme theme, Vector2 centre, PickupCategory category)
    {
        Vector2 At(float x, float y) => centre + new Vector2(x, y);
        painter.CircleFill(centre, 32f, theme.Surface2, 48);
        painter.Circle(centre, 32f, theme.Line2, 1.4f, 48);
        switch (category)
        {
            case PickupCategory.CommonMaterial:
                painter.ConvexFill([At(-17, 9), At(-12, -8), At(1, -15), At(14, -7), At(17, 8), At(5, 15), At(-9, 15)], theme.Ink3);
                painter.ConvexFill([At(-12, -8), At(1, -15), At(4, -2), At(-6, 3)], theme.Ink2);
                painter.ConvexFill([At(4, -2), At(14, -7), At(17, 8), At(7, 8)], theme.Accent);
                break;
            case PickupCategory.RareMaterial:
                painter.PolygonFill([At(0, -19), At(10, -8), At(11, 4), At(0, 15), At(-11, 4), At(-10, -8)], theme.Mint);
                painter.Line(At(0, -14), At(0, 20), theme.Surface2, 2f);
                painter.Line(At(0, 2), At(7, -5), theme.Surface2, 1.5f);
                painter.Line(At(0, 2), At(-7, -5), theme.Surface2, 1.5f);
                break;
            default:
                painter.CircleFill(centre, 18f, theme.Accent, 12);
                painter.Circle(centre, 13f, theme.Surface2, 1.5f, 32);
                painter.Diamond(centre, 8f, theme.Surface2);
                break;
        }
    }
}
