using System.Numerics;

namespace Laniakea.Rendering;

/// <summary>Line icons drawn from vectors on a 20 × 20 grid, scaled to the box.</summary>
internal static class Icons
{
    public static void Draw(Painter p, Icon icon, Rect box, Vector4 colour)
    {
        var size = MathF.Min(box.W, box.H);
        if (size <= 0f || icon == Icon.None) return;

        var ox = box.X + (box.W - size) * 0.5f;
        var oy = box.Y + (box.H - size) * 0.5f;
        var s = size / 20f;
        var stroke = MathF.Max(1.1f, 1.35f * s);

        Vector2 P(float x, float y) => new(ox + x * s, oy + y * s);

        switch (icon)
        {
            case Icon.Aim:
                p.Circle(P(10, 10), 6.2f * s, colour, 1.5f * s);
                p.Line(P(10, 1.8f), P(10, 4.8f), colour, 1.5f * s);
                p.Line(P(10, 15.2f), P(10, 18.2f), colour, 1.5f * s);
                p.Line(P(1.8f, 10), P(4.8f, 10), colour, 1.5f * s);
                p.Line(P(15.2f, 10), P(18.2f, 10), colour, 1.5f * s);
                p.CircleFill(P(10, 10), 1.4f * s, colour);
                break;

            case Icon.Bolt:
                p.Polyline([
                    P(11.2f, 2f), P(4.6f, 10.6f), P(8.8f, 10.6f),
                    P(8.4f, 18f), P(15.2f, 9.2f), P(10.8f, 9.2f), P(11.2f, 2f),
                ], colour, stroke);
                break;

            case Icon.Eye:
                p.Ellipse(P(10, 10), new Vector2(8.2f * s, 5.2f * s), colour, stroke);
                p.Circle(P(10, 10), 2.6f * s, colour, stroke);
                break;

            case Icon.Layers:
                p.Polyline([P(10, 2.2f), P(17, 5.7f), P(10, 9.2f), P(3, 5.7f), P(10, 2.2f)], colour, 1.3f * s);
                p.Polyline([P(3, 10), P(10, 13.5f), P(17, 10)], colour, 1.3f * s);
                p.Polyline([P(3, 14.2f), P(10, 17.7f), P(17, 14.2f)], colour, 1.3f * s);
                break;

            case Icon.Radar:
                p.Circle(P(10, 10), 7.2f * s, colour, stroke);
                p.Line(P(10, 10), P(10, 2.8f), colour, 1.3f * s);
                p.Line(P(10, 10), P(14.8f, 14.8f), colour, 1.3f * s);
                p.CircleFill(P(10, 10), 1.2f * s, colour);
                break;

            case Icon.Sliders:
                p.Line(P(3, 5.4f), P(17, 5.4f), colour, 1.3f * s);
                p.Line(P(3, 10), P(17, 10), colour, 1.3f * s);
                p.Line(P(3, 14.6f), P(17, 14.6f), colour, 1.3f * s);
                p.CircleFill(P(7, 5.4f), 1.7f * s, colour);
                p.CircleFill(P(13, 10), 1.7f * s, colour);
                p.CircleFill(P(6, 14.6f), 1.7f * s, colour);
                break;

            case Icon.Shield:
                p.Polyline([
                    P(10, 2.4f), P(16.5f, 5f), P(16.5f, 10f), P(16.5f, 10f),
                    P(13.5f, 14.2f), P(10, 17.6f), P(6.5f, 14.2f), P(3.5f, 10f),
                    P(3.5f, 5f), P(10, 2.4f),
                ], colour, 1.2f * s);
                p.Polyline([P(7.1f, 9.8f), P(9.1f, 11.8f), P(12.9f, 7.8f)], colour, 1.3f * s);
                break;

            case Icon.Crosshair:
                p.Circle(P(10, 10), 4.8f * s, colour, 1.2f * s);
                p.Line(P(10, 1.4f), P(10, 3.6f), colour, 1.2f * s);
                p.Line(P(10, 16.4f), P(10, 18.6f), colour, 1.2f * s);
                p.Line(P(1.4f, 10), P(3.6f, 10), colour, 1.2f * s);
                p.Line(P(16.4f, 10), P(18.6f, 10), colour, 1.2f * s);
                p.Line(P(10, 5.6f), P(10, 10.4f), colour, 1.1f * s);
                p.Line(P(5.6f, 10), P(10.4f, 10), colour, 1.1f * s);
                break;

            case Icon.Search:
                p.Circle(P(8.6f, 8.6f), 5.2f * s, colour, 1.4f * s);
                p.Line(P(12.6f, 12.6f), P(16.8f, 16.8f), colour, 1.4f * s);
                break;

            case Icon.ChevronDown:
                p.Polyline([P(4, 7), P(10, 13), P(16, 7)], colour, stroke);
                break;

            case Icon.ChevronUp:
                p.Polyline([P(4, 13), P(10, 7), P(16, 13)], colour, stroke);
                break;

            case Icon.Power:
                p.Arc(P(10, 10.8f), 6.6f * s, -MathF.PI / 2f + 0.75f, MathF.PI * 1.5f - 0.75f, colour, 1.5f * s);
                p.Line(P(10, 2.2f), P(10, 9.6f), colour, 1.5f * s);
                break;

            case Icon.User:
                p.Circle(P(10, 6.8f), 3.4f * s, colour, stroke);
                p.Arc(P(10, 18.2f), 6.6f * s, MathF.PI * 1.08f, MathF.PI * 1.92f, colour, stroke);
                break;

            case Icon.Globe:
                p.Circle(P(10, 10), 7.4f * s, colour, stroke);
                p.Ellipse(P(10, 10), new Vector2(3.2f * s, 7.4f * s), colour, 1.2f * s);
                p.Line(P(2.8f, 10), P(17.2f, 10), colour, 1.2f * s);
                break;

            case Icon.Move:
                p.Line(P(10, 2.4f), P(10, 17.6f), colour, 1.3f * s);
                p.Line(P(2.4f, 10), P(17.6f, 10), colour, 1.3f * s);
                p.Polyline([P(7.6f, 4.8f), P(10, 2.4f), P(12.4f, 4.8f)], colour, 1.3f * s);
                p.Polyline([P(7.6f, 15.2f), P(10, 17.6f), P(12.4f, 15.2f)], colour, 1.3f * s);
                p.Polyline([P(4.8f, 7.6f), P(2.4f, 10), P(4.8f, 12.4f)], colour, 1.3f * s);
                p.Polyline([P(15.2f, 7.6f), P(17.6f, 10), P(15.2f, 12.4f)], colour, 1.3f * s);
                break;

            case Icon.Sun:
                p.Circle(P(10, 10), 3.6f * s, colour, stroke);
                for (var i = 0; i < 8; i++)
                {
                    var angle = i * MathF.PI / 4f;
                    var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                    p.Line(P(10, 10) + direction * 5.8f * s, P(10, 10) + direction * 8f * s, colour, 1.3f * s);
                }
                break;

            case Icon.Gear:
                p.Circle(P(10, 10), 2.6f * s, colour, stroke);
                p.Circle(P(10, 10), 5.6f * s, colour, stroke);
                for (var i = 0; i < 8; i++)
                {
                    var angle = i * MathF.PI / 4f;
                    var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                    p.Line(P(10, 10) + direction * 5.6f * s, P(10, 10) + direction * 8.2f * s, colour, 2.2f * s);
                }
                break;

            case Icon.Folder:
                p.Polyline([P(2.6f, 5.2f), P(7.6f, 5.2f), P(9.4f, 7f), P(17.4f, 7f), P(17.4f, 15.6f), P(2.6f, 15.6f)], colour, stroke, closed: true);
                p.Line(P(2.6f, 9.4f), P(17.4f, 9.4f), colour, 1.1f * s);
                break;

            case Icon.Palette:
                p.Arc(P(10, 10), 7.4f * s, MathF.PI * 0.62f, MathF.PI * 2.32f, colour, stroke);
                p.Polyline([P(12.2f, 16.9f), P(11.2f, 14.2f), P(13.6f, 12.8f), P(17.2f, 13.6f)], colour, stroke);
                p.CircleFill(P(6.4f, 8.6f), 1.3f * s, colour);
                p.CircleFill(P(9.6f, 5.6f), 1.3f * s, colour);
                p.CircleFill(P(13.6f, 7.4f), 1.3f * s, colour);
                break;

            case Icon.Picture:
                p.Border(new Rect(ox + 2.4f * s, oy + 3.6f * s, 15.2f * s, 12.8f * s), colour, 1.6f * s, 1.3f * s);
                p.Polyline([P(2.8f, 14.4f), P(7.4f, 9.6f), P(11f, 13f), P(13.4f, 10.8f), P(17.2f, 14.2f)], colour, 1.3f * s);
                p.CircleFill(P(13.4f, 7.2f), 1.4f * s, colour);
                break;

            case Icon.Monitor:
                p.Border(new Rect(ox + 2.4f * s, oy + 3.4f * s, 15.2f * s, 10.4f * s), colour, 1.6f * s, 1.3f * s);
                p.Line(P(10, 13.8f), P(10, 16.6f), colour, 1.3f * s);
                p.Line(P(6.6f, 16.6f), P(13.4f, 16.6f), colour, 1.3f * s);
                break;
        }
    }
}
