using System.Numerics;

namespace Laniakea.Rendering;

/// <summary>
/// A round profile picture: the user's picture if it loads, otherwise the
/// reference menu's helmet glyph. A small mint dot can mark "online".
/// </summary>
internal static class Avatar
{
    /// <summary>Draws a round profile picture (the picture at <paramref name="picture"/>, or a placeholder) in <paramref name="box"/>, with an optional online dot.</summary>
    public static void Draw(Painter p, Theme t, Rect box, string? picture, bool dot = false)
    {
        var centre = box.Center;
        var size = MathF.Min(box.W, box.H);
        var radius = size * 0.5f;
        var circle = new Rect(centre.X - radius, centre.Y - radius, size, size);

        if (Textures.TryGet(picture, out var texture, out var textureSize))
        {
            p.Image(circle, texture, textureSize, radius);
        }
        else
        {
            p.CircleFill(centre, radius, t.Surface2, 40);
            DrawHelmet(p, t, centre, size);
        }
        p.Circle(centre, radius - 0.5f, t.AccentLine, 1f, 40);

        if (!dot) return;
        var at = new Vector2(circle.Right - size * 0.1f, circle.Bottom - size * 0.1f);
        var dotRadius = MathF.Max(3.5f, size * 0.11f);
        p.CircleFill(at, dotRadius + 1f, t.Sidebar, 20);
        p.CircleFill(at, dotRadius, t.Mint, 20);
    }

    // Reference DrawAvatar: helmet, visor, shoulders.
    private static void DrawHelmet(Painter p, Theme t, Vector2 centre, float size)
    {
        p.EllipseFill(centre + new Vector2(0f, -size * 0.05f), new Vector2(size * 0.27f, size * 0.30f), t.ZonePicker.PlateSelected, 32);
        var visor = new Rect(centre.X - size * 0.17f, centre.Y - size * 0.02f, size * 0.34f, MathF.Max(3f, size * 0.08f));
        p.Fill(visor, t.Accent2, 1.5f);
        p.EllipseFill(centre + new Vector2(0f, size * 0.29f), new Vector2(size * 0.27f, size * 0.19f), t.ZonePicker.PlateHot, 32);
    }
}
