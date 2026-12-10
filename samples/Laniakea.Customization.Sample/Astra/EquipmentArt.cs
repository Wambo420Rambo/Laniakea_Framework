using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra;

/// <summary>A silhouette for each piece of equipment, as points on a 100 × 60 canvas. No picture files: they scale and take any colour.</summary>
public static class EquipmentArt
{
    private static readonly Vector2 Canvas = new(100f, 60f);

    private static readonly Dictionary<string, Vector2[][]> Shapes = new()
    {
        ["Pulse Rifle"] =
        [
            [new(2, 24), new(26, 24), new(33, 17), new(68, 17), new(72, 22), new(84, 22), new(84, 34), new(70, 34), new(66, 38), new(54, 38), new(50, 54), new(40, 54), new(43, 38), new(30, 36), new(12, 44), new(2, 44)],
            [new(86, 25), new(99, 25), new(99, 31), new(86, 31)],
            [new(38, 11), new(58, 11), new(58, 15), new(38, 15)],
        ],
        ["Precision Rifle"] =
        [
            [new(1, 28), new(20, 26), new(27, 22), new(60, 22), new(63, 25), new(99, 25), new(99, 28), new(63, 30), new(58, 35), new(46, 35), new(42, 49), new(33, 49), new(36, 35), new(24, 34), new(8, 42), new(1, 42)],
            [new(32, 10), new(60, 12), new(60, 17), new(32, 19)],
            [new(72, 30), new(75, 30), new(70, 46), new(67, 46)],
        ],
        ["Support Tool"] =
        [
            [new(4, 20), new(52, 20), new(58, 14), new(76, 14), new(76, 40), new(58, 40), new(54, 36), new(46, 36), new(42, 52), new(31, 52), new(35, 36), new(4, 36)],
            [new(79, 10), new(86, 10), new(86, 44), new(79, 44)],
            [new(89, 16), new(95, 16), new(95, 38), new(89, 38)],
        ],
        ["Sidearm"] =
        [
            [new(20, 12), new(84, 12), new(84, 24), new(52, 26), new(48, 33), new(40, 33), new(34, 55), new(17, 55), new(25, 28), new(20, 26)],
        ],
        ["Scanner"] =
        [
            [new(34, 6), new(66, 6), new(70, 10), new(70, 34), new(64, 40), new(58, 40), new(58, 56), new(42, 56), new(42, 40), new(36, 40), new(30, 34), new(30, 10)],
        ],
        ["Repair Kit"] =
        [
            [new(22, 10), new(34, 4), new(32, 14), new(40, 20), new(48, 14), new(48, 27), new(40, 32), new(72, 50), new(66, 58), new(33, 37), new(24, 34), new(18, 24)],
            [new(66, 8), new(78, 8), new(84, 18), new(78, 28), new(66, 28), new(60, 18)],
        ],
        ["Shield"] =
        [
            [new(50, 2), new(76, 11), new(74, 34), new(64, 48), new(50, 58), new(36, 48), new(26, 34), new(24, 11)],
        ],
        ["Beacon"] =
        [
            [new(46, 22), new(54, 22), new(64, 56), new(55, 56), new(50, 36), new(45, 56), new(36, 56)],
            [new(50, 8), new(56, 14), new(50, 20), new(44, 14)],
        ],
        ["Med Kit"] =
        [
            [new(38, 6), new(62, 6), new(62, 14), new(82, 14), new(82, 56), new(18, 56), new(18, 14), new(38, 14)],
        ],
    };

    /// <summary>Draws <paramref name="item"/> as big as fits in <paramref name="area"/>. <paramref name="ground"/> is the colour behind it, for the cut-outs.</summary>
    public static void Draw(Painter painter, Rect area, string item, Vector4 colour, Vector4 ground)
    {
        if (!Shapes.TryGetValue(item, out var shapes)) return;
        var scale = MathF.Min(area.W / Canvas.X, area.H / Canvas.Y);
        var origin = area.Center - Canvas * scale * 0.5f;

        Span<Vector2> points = stackalloc Vector2[20];
        foreach (var shape in shapes)
        {
            for (var i = 0; i < shape.Length; i++) points[i] = origin + shape[i] * scale;
            painter.PolygonFill(points[..shape.Length], colour);
        }
        DrawDetails(painter, item, origin, scale, colour, ground);
    }

    private static void DrawDetails(Painter painter, string item, Vector2 origin, float scale, Vector4 colour, Vector4 ground)
    {
        Vector2 At(float x, float y) => origin + new Vector2(x, y) * scale;
        Rect Box(float x, float y, float w, float h) => Rect.FromPoints(At(x, y), At(x + w, y + h));
        switch (item)
        {
            case "Pulse Rifle": painter.Fill(Box(40, 23, 24, 4), ground); break;
            case "Support Tool": painter.Fill(Box(10, 26, 30, 4), ground); break;
            case "Sidearm": painter.Fill(Box(58, 17, 20, 2.5f), ground); break;
            case "Scanner":
                painter.Fill(Box(35, 11, 30, 22), ground);
                painter.Arc(At(50, 31), 12f * scale, -2.6f, -0.5f, colour, 2f * scale);
                painter.Arc(At(50, 31), 6f * scale, -2.6f, -0.5f, colour, 2f * scale);
                break;
            case "Repair Kit": painter.CircleFill(At(72, 18), 5f * scale, ground, 20); break;
            case "Shield": painter.PolygonFill([At(50, 10), At(50, 49), At(35, 35), At(32, 16)], Painter.WithAlpha(ground, 0.55f)); break;
            case "Beacon":
                foreach (var radius in (ReadOnlySpan<float>)[13f, 22f])
                {
                    painter.Arc(At(50, 14), radius * scale, -0.7f, 0.7f, colour, 2.5f * scale);
                    painter.Arc(At(50, 14), radius * scale, MathF.PI - 0.7f, MathF.PI + 0.7f, colour, 2.5f * scale);
                }
                break;
            case "Med Kit":
                painter.Fill(Box(43, 9.5f, 14, 4.5f), ground);
                painter.Fill(Box(45.5f, 23, 9, 25), ground);
                painter.Fill(Box(37.5f, 31, 25, 9), ground);
                break;
        }
    }
}
