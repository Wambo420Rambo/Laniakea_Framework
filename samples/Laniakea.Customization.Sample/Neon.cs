using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization;

/// <summary>
/// The look both menus share: dark glass, thin bright edges and light that spills over them. Only drawing, no
/// input. The colours come from the theme, so Astra is violet and Wayfinder ice blue with the same code.
/// </summary>
public static class Neon
{
    public const float SwitchWidth = 46f;

    /// <summary>A page's icon: its <see cref="MenuPage.IconName"/> when that custom icon exists, else its <see cref="MenuPage.Icon"/>.</summary>
    public static void PageIcon(Painter painter, MenuPage page, Rect box, Vector4 colour)
    {
        if (page.IconName is null || !painter.Icon(page.IconName, box, colour))
            painter.Icon(page.Icon, box, colour);
    }

    /// <summary>Light around a rounded shape: outlines that get wider and fainter.</summary>
    public static void Glow(Painter painter, Rect area, Vector4 colour, float radius, float strength = 1f, int reach = 7)
    {
        for (var i = 1; i <= reach; i++)
        {
            var fade = 1f - (i - 1f) / reach;
            painter.Border(area.Inset(-i), Painter.WithAlpha(colour, 0.26f * fade * fade * strength), radius + i, 1.5f);
        }
    }

    /// <summary>A pane of dark glass with a bright upper edge. <paramref name="on"/> lights it up, from 0 to 1.</summary>
    public static void Panel(Painter painter, Theme theme, Rect area, float radius, float on = 0f, bool hovered = false)
    {
        if (on > 0f) Glow(painter, area, theme.Accent, radius, on);
        painter.Fill(area, theme.Surface, radius);
        if (hovered) painter.Fill(area, theme.Hover, radius);
        painter.Fill(area, Painter.WithAlpha(theme.Accent, 0.24f * on), radius);
        painter.Border(area, Vector4.Lerp(hovered ? theme.AccentLine : theme.Line, theme.Accent, on), radius, 1f + 0.4f * on);
        Edge(painter, theme, area, radius, 0.7f + 0.3f * on);
    }

    /// <summary>The reflection along a pane's upper edge, brightest in the middle.</summary>
    public static void Edge(Painter painter, Theme theme, Rect area, float radius, float strength)
    {
        var (bright, clear) = (Painter.WithAlpha(theme.Accent2, strength), Painter.WithAlpha(theme.Accent2, 0f));
        var half = new Rect(area.X + radius, area.Y, area.W * 0.5f - radius, 1.5f);
        painter.GradientFill(half, clear, bright, bright, clear);
        painter.GradientFill(half with { X = half.Right }, bright, clear, clear, bright);
    }

    /// <summary>A switch; <paramref name="on"/> goes from 0 to 1 while it moves.</summary>
    public static void Switch(Painter painter, Theme theme, Rect area, float on, bool hovered)
    {
        var pill = new Rect(area.Right - SwitchWidth, area.Center.Y - 12f, SwitchWidth, 24f);
        if (on > 0f) Glow(painter, pill, theme.Accent, 12f, on, 5);
        painter.Fill(pill, Vector4.Lerp(theme.Surface2, theme.Accent, on), 12f);
        painter.Border(pill, Vector4.Lerp(hovered ? theme.Accent : theme.Line2, theme.Accent2, on), 12f, 1.2f);
        painter.CircleFill(new Vector2(pill.X + 12f + (pill.W - 24f) * on, pill.Center.Y), 8f, Vector4.Lerp(theme.Ink2, Vector4.One, on), 28);
    }

    /// <summary>A slider's rail, filled up to <paramref name="part"/> (0 to 1), with its knob.</summary>
    public static void Rail(Painter painter, Theme theme, Rect track, float part, bool active)
    {
        var rail = new Rect(track.X, track.Center.Y - 2.5f, track.W, 5f);
        var filled = rail with { W = MathF.Max(5f, rail.W * part) };
        painter.Fill(rail, theme.Rail, 2.5f);
        Glow(painter, filled, theme.Accent, 2.5f, 0.7f, 4);
        painter.Fill(filled, theme.Accent, 2.5f);

        var knob = new Vector2(rail.X + rail.W * part, rail.Center.Y);
        painter.CircleFill(knob, active ? 14f : 11f, Painter.WithAlpha(theme.Accent, 0.3f), 32);
        painter.CircleFill(knob, 8f, theme.Accent, 28);
        painter.CircleFill(knob, 5f, theme.Accent2, 24);
    }

    /// <summary>A value in a small frame, right of a slider.</summary>
    public static void Value(Painter painter, Theme theme, Rect area, string text)
    {
        var box = new Rect(area.X, area.Center.Y - 14f, area.W, 28f);
        painter.Fill(box, theme.Surface2, 6f);
        painter.Border(box, theme.Line2, 6f);
        painter.Text(TextStyle.Body, box, text, theme.Ink, Align.Center);
    }

    /// <summary>A button: filled with <paramref name="colour"/> when it is the <paramref name="main"/> one, else only its outline.</summary>
    public static void Button(Painter painter, Theme theme, Rect area, string text, Vector4 colour, bool main, bool hovered)
    {
        if (main || hovered) Glow(painter, area, colour, 8f, hovered ? 1f : 0.6f);
        painter.Fill(area, main ? colour : Painter.WithAlpha(hovered ? colour : theme.Surface2, hovered ? 0.3f : 0.85f), 8f);
        painter.Border(area, main ? theme.Accent2 : hovered ? colour : theme.Line2, 8f, 1.2f);
        painter.Text(TextStyle.Body, area, text, main ? theme.Base with { W = 1f } : theme.Ink, Align.Center);
    }

    /// <summary>The X that closes the menu.</summary>
    public static void Close(Painter painter, Theme theme, Rect area, bool hovered)
    {
        Panel(painter, theme, area, 8f, hovered ? 1f : 0f);
        var (arm, ink) = (new Vector2(5f, 5f), hovered ? theme.Ink : theme.Ink2);
        painter.Line(area.Center - arm, area.Center + arm, ink, 1.8f);
        painter.Line(area.Center + arm * new Vector2(1f, -1f), area.Center + arm * new Vector2(-1f, 1f), ink, 1.8f);
    }
}
