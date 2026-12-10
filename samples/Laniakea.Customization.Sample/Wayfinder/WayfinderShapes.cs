using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder;

/// <summary>Wayfinder's own shapes, without any input. What it shares with Astra is in <see cref="Neon"/>.</summary>
public static class WayfinderShapes
{
    /// <summary>A picture's frame: a bright rounded edge with light around it.</summary>
    public static void Frame(Painter painter, Theme theme, Rect area, Vector4 colour, bool lit = false)
    {
        if (lit) Neon.Glow(painter, area, theme.Accent, theme.CardRadius);
        painter.Border(area, colour, theme.CardRadius, 1.4f);
    }

    /// <summary><c>ui.Card</c> with the heading the settings pages' sections have.</summary>
    public static void Sheet(Ui ui, Icon icon, string title, Action<Ui> body)
    {
        var (theme, painter, start) = (ui.Theme, ui.Painter, ui.Cursor);
        ui.Card("", card =>
        {
            card.Spacer(16f); // room for the heading, which takes the place of the card's own title
            body(card);
        }, id: title);
        painter.Icon(icon, new Rect(start.X + theme.CardPaddingX, start.Y + 18f, 15f, 15f), theme.Ink2);
        painter.Text(TextStyle.Caption, new Rect(start.X + theme.CardPaddingX + 24f, start.Y + 14f, 400f, 22f), title, theme.Ink2);
    }

    /// <summary>An eight-pointed compass rose, Wayfinder's sign; the point to <paramref name="heading"/> (radians, 0 = north) is lit.</summary>
    public static void Rose(Painter painter, Theme theme, Vector2 centre, float radius, float heading)
    {
        for (var layer = 5; layer >= 1; layer--)
            painter.CircleFill(centre, radius * (0.5f + layer * 0.12f), Painter.WithAlpha(theme.Accent, 0.05f), 48);
        painter.Circle(centre, radius * 0.72f, theme.AccentLine, 1.4f, 64);
        for (var i = 0; i < 8; i++)
        {
            // The short points (odd) first, so north, east, south and west lie on top.
            var point = i < 4 ? i * 2 + 1 : (i - 4) * 2;
            var angle = point * MathF.PI / 4f;
            var length = radius * (point % 2 == 0 ? 1f : 0.6f);
            var direction = new Vector2(MathF.Sin(angle), -MathF.Cos(angle));
            var side = new Vector2(-direction.Y, direction.X) * radius * 0.12f;
            var waist = centre + direction * radius * 0.18f;
            var lit = MathF.Abs(angle - heading) < 0.1f;
            painter.ConvexFill([centre, waist + side, centre + direction * length], lit ? theme.Ink : theme.Accent);
            painter.ConvexFill([centre, centre + direction * length, waist - side], lit ? theme.Accent2 : Painter.WithAlpha(theme.Accent, 0.55f));
        }
        painter.CircleFill(centre, radius * 0.09f, theme.Ink, 20);
    }
}
