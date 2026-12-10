using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra;

/// <summary>
/// The picture behind the menu. The window, the Appearance page's tiles and its preview all draw
/// it with this, each in its own size.
/// </summary>
public static class AstraScene
{
    // Where the character's head is in the picture, as a share of its height.
    private const float HeadY = 0.24f;

    public static void Draw(Painter painter, Theme theme, Rect area, SidebarArtwork artwork, float radius)
    {
        painter.Fill(area, AstraTheme.Night(theme), radius);
        if (artwork == SidebarArtwork.Minimal) return; // works without any picture

        SamplePictures.Cover(painter, SamplePictures.AstraBackground, area, radius);
        painter.Fill(area, Painter.WithAlpha(theme.Accent, 0.07f), radius);

        painter.PushClip(area.Inset(1f));
        // A wide area has the character beside the navigation, a narrow one in its middle.
        var foot = new Vector2(area.X + MathF.Min(area.W * 0.5f, area.H * 0.385f), area.Bottom);
        if (artwork == SidebarArtwork.Orbit)
        {
            DrawOrbit(painter, theme, new Vector2(foot.X, area.Y + area.H * HeadY), area.H);
            SamplePictures.Stand(painter, SamplePictures.AstraCharacter, foot, area.H);
        }
        else
        {
            DrawNebula(painter, theme, new Vector2(foot.X, area.Y + area.H * 0.45f), area.H);
        }
        painter.PopClip();
    }

    private static void DrawOrbit(Painter painter, Theme theme, Vector2 centre, float height)
    {
        for (var ring = 1; ring <= 3; ring++)
        {
            var radius = height * (0.12f + 0.08f * ring);
            painter.Circle(centre, radius, Painter.WithAlpha(theme.Accent2, 0.5f - ring * 0.11f), 1.4f, 96);
            var angle = ring * 2.1f;
            painter.CircleFill(centre + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius, height * 0.006f, theme.Accent2, 16);
        }
    }

    // Many faint ellipses on top of each other read as one soft cloud.
    private static void DrawNebula(Painter painter, Theme theme, Vector2 centre, float height)
    {
        for (var layer = 24; layer >= 1; layer--)
        {
            var radius = new Vector2(height * 0.014f, height * 0.018f) * layer;
            painter.EllipseFill(centre, radius, Painter.WithAlpha(theme.Accent, 0.02f), 48);
            painter.EllipseFill(centre + new Vector2(height * 0.08f, -height * 0.14f), radius * 0.6f, Painter.WithAlpha(theme.Accent2, 0.016f), 48);
        }
    }

    /// <summary>The operator's face in a ring.</summary>
    public static void Portrait(Painter painter, Theme theme, Vector2 centre, float radius)
    {
        var box = new Rect(centre.X - radius, centre.Y - radius, radius * 2f, radius * 2f);
        Neon.Glow(painter, box, theme.Accent, radius, 0.9f);
        painter.CircleFill(centre, radius, theme.Surface3, 64);
        if (!SamplePictures.Cover(painter, SamplePictures.AstraPortrait, box, radius))
            painter.Icon(Icon.User, box.Inset(radius * 0.5f), theme.Accent2);
        painter.Circle(centre, radius, theme.Accent2, 1.6f, 64);
    }

    /// <summary>A four-pointed star, Astra's sign.</summary>
    public static void Star(Painter painter, Vector2 centre, float radius, Vector4 colour)
    {
        var waist = radius * 0.2f;
        painter.PolygonFill(
        [
            centre - new Vector2(0f, radius), centre + new Vector2(waist, -waist), centre + new Vector2(radius, 0f), centre + new Vector2(waist, waist),
            centre + new Vector2(0f, radius), centre + new Vector2(-waist, waist), centre - new Vector2(radius, 0f), centre - new Vector2(waist, waist),
        ], colour);
    }
}
