using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder;

/// <summary>
/// Draws the HUD's parts into any rectangle. The panels, the preview and the profile cards all call it
/// with a <see cref="WorldSettings"/>, so they always look alike.
/// </summary>
public static class HudView
{
    public const float CompassHeight = 58f;
    public const float StaminaHeight = 34f;

    private const float PartWidth = 210f;
    private const int StaminaFields = 10;

    private static readonly string StaminaText = $"{SampleWorld.Stamina} / {SampleWorld.MaxStamina}";

    /// <summary>The size of a part that is <paramref name="size"/> big at 100 %.</summary>
    public static float Scaled(WorldSettings world, float size) => size * world.HudScale / 100f;

    /// <summary>The valley in a frame, with the parts of the HUD that are turned on.</summary>
    public static void DrawScene(Painter painter, Theme theme, Rect area, WorldSettings world, Vector4 frame, bool lit = false)
    {
        // The sky stands in for the picture when the file is missing.
        painter.GradientFill(area.Inset(4f), theme.Surface3, theme.Surface3, theme.Accent, theme.Accent);
        SamplePictures.Cover(painter, SamplePictures.WayfinderView, area, theme.CardRadius);
        var width = MathF.Min(Scaled(world, PartWidth), area.W - 32f);
        painter.PushClip(area);
        if (world.ShowCompass)
            DrawCompass(painter, theme, new Rect(area.Center.X - width * 0.5f, area.Y + 16f, width, Scaled(world, CompassHeight)), world);
        if (world.ShowObjectiveMarker)
            DrawObjectiveMarker(painter, theme, area.Min + new Vector2(0.72f, 0.27f) * area.Size, world);
        if (world.ShowStaminaBar)
        {
            var height = Scaled(world, StaminaHeight);
            DrawStamina(painter, theme, new Rect(area.X + 18f, area.Bottom - 18f - height, width, height), world);
        }
        painter.PopClip();
        WayfinderShapes.Frame(painter, theme, area, frame, lit);
    }

    /// <summary>A strip of the horizon with north-east in the middle, then the objective and its distance.</summary>
    public static void DrawCompass(Painter painter, Theme theme, Rect area, WorldSettings world)
    {
        painter = painter.Faded(world.HudOpacity / 100f);
        var (centre, size) = (area.Center.X, Scaled(world, theme.BodyFontSize));
        var strip = new Rect(area.X, area.Y, area.W, size * 1.6f);
        var (dark, clear) = (Painter.WithAlpha(theme.Base, 0.75f), Painter.WithAlpha(theme.Base, 0f));
        painter.GradientFill(strip with { W = strip.W * 0.5f }, clear, dark, dark, clear);
        painter.GradientFill(strip with { X = centre, W = strip.W * 0.5f }, dark, clear, clear, dark);

        for (var mark = -4; mark <= 4; mark++)
            if (mark % 3 != 0)
                painter.Line(new Vector2(centre + mark * area.W * 0.115f, strip.Bottom - size * 0.5f), new Vector2(centre + mark * area.W * 0.115f, strip.Bottom - 2f), theme.Ink2, 1.5f);
        painter.TextAt(new Vector2(centre - area.W * 0.345f, strip.Y + size * 0.2f), "N", theme.Ink2, size, Align.Center);
        painter.TextAt(new Vector2(centre, strip.Y + size * 0.2f), SampleWorld.ShortDirection, theme.Accent2, size, Align.Center);
        painter.TextAt(new Vector2(centre + area.W * 0.345f, strip.Y + size * 0.2f), "E", theme.Ink2, size, Align.Center);
        painter.Diamond(new Vector2(centre, strip.Bottom), Scaled(world, 4f), theme.Accent);

        painter.TextAt(new Vector2(centre, strip.Bottom + size * 0.45f), ObjectiveText, theme.Ink, size * 0.9f, Align.Center);
    }

    private const string ObjectiveText = SampleWorld.ObjectivePlace + " · " + SampleWorld.Distance;

    /// <summary>"72 / 100" above ten slanted fields.</summary>
    public static void DrawStamina(Painter painter, Theme theme, Rect area, WorldSettings world)
    {
        painter = painter.Faded(world.HudOpacity / 100f);
        var size = Scaled(world, theme.BodyFontSize);
        painter.TextAt(area.Min, StaminaText, theme.Ink, size);

        var (top, height, width) = (area.Y + size * 1.4f, Scaled(world, 10f), area.W / StaminaFields);
        void DrawFields(Vector4 colour)
        {
            for (var i = 0; i < StaminaFields; i++)
            {
                var x = area.X + i * width;
                painter.ConvexFill([new(x + 4f, top), new(x + width, top), new(x + width - 4f, top + height), new(x, top + height)], colour);
            }
        }

        DrawFields(Painter.WithAlpha(theme.Base, 0.75f));
        painter.PushClip(new Rect(area.X, top, area.W * SampleWorld.Stamina / SampleWorld.MaxStamina, height + 1f));
        DrawFields(theme.Mint);
        painter.PopClip();
    }

    /// <summary>The marker that floats over the objective in the world.</summary>
    public static void DrawObjectiveMarker(Painter painter, Theme theme, Vector2 centre, WorldSettings world)
    {
        painter = painter.Faded(world.HudOpacity / 100f);
        var size = Scaled(world, theme.BodyFontSize);
        painter.Diamond(centre, Scaled(world, 12f), theme.Base);
        painter.Diamond(centre, Scaled(world, 10f), theme.Accent);
        painter.Diamond(centre, Scaled(world, 4f), theme.Base);
        painter.TextAt(centre + new Vector2(0f, size), SampleWorld.Distance, theme.Ink, size, Align.Center);
    }
}
