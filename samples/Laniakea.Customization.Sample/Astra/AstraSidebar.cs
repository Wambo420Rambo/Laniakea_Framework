using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra;

/// <summary>
/// The sidebar: draw from the current state, and tell the shell when the user picks a page.
/// It takes any area, so it also works on its own: <c>DrawSidebar = shell => sidebar.Draw(shell, shell.Area)</c>.
/// </summary>
public sealed class AstraSidebar
{
    private const float NavigationTop = 150f;

    public void Draw(MenuShell shell, Rect area)
    {
        var (theme, painter) = (shell.Theme, shell.Painter);
        DrawShade(painter, theme, area, theme.WindowRadius);

        var inner = new Rect(area.X + theme.SidebarPadding, area.Y, area.W - theme.SidebarPadding * 2f, area.H);
        DrawWordmark(painter, theme, inner.Min + new Vector2(26f, 66f), shell.Title);
        DrawNavigation(shell, inner, area.Y + NavigationTop);

        var footer = new Rect(inner.X + 8f, inner.Bottom - 48f, inner.W, 24f);
        painter.Text(TextStyle.Caption, footer, "///", theme.Accent);
        painter.Text(TextStyle.Caption, footer with { X = footer.X + 24f }, "Demo 1.0", theme.Ink2);
    }

    /// <summary>The dark that keeps the text readable on the picture. Sidebar opacity is in the theme's colours.</summary>
    public static void DrawShade(Painter painter, Theme theme, Rect area, float radius)
    {
        painter.VerticalGradientLeftRounded(area, theme.SidebarTop, theme.Sidebar, theme.SidebarBottom, radius, 0.5f);
        var fade = new Rect(area.Right, area.Y, area.W * 0.4f, area.H * 0.5f);
        var clear = Painter.WithAlpha(theme.Sidebar, 0f);
        painter.GradientFill(fade, theme.SidebarTop, clear, clear, theme.Sidebar);
        painter.GradientFill(fade with { Y = fade.Bottom }, theme.Sidebar, clear, clear, theme.SidebarBottom);
    }

    private static void DrawWordmark(Painter painter, Theme theme, Vector2 star, string title)
    {
        for (var layer = 4; layer >= 1; layer--)
            AstraScene.Star(painter, star, 22f + layer * 4f, Painter.WithAlpha(theme.Accent, 0.12f));
        AstraScene.Star(painter, star, 24f, theme.Accent);
        AstraScene.Star(painter, star, 13f, theme.Ink);
        AstraScene.Star(painter, star + new Vector2(22f, -26f), 8f, theme.Ink);
        painter.Text(TextStyle.Title, new Rect(star.X + 32f, star.Y - 28f, 160f, 40f), title, theme.Ink);
        painter.Text(TextStyle.Caption, new Rect(star.X + 34f, star.Y + 12f, 160f, 18f), "CUSTOM UI", theme.Accent2);
    }

    private static void DrawNavigation(MenuShell shell, Rect inner, float top)
    {
        var (theme, painter) = (shell.Theme, shell.Painter);
        var step = theme.NavItemHeight + theme.NavItemGap;
        var selected = 0;
        for (var i = 0; i < shell.Pages.Count; i++)
            if (shell.Pages[i] == shell.Page) selected = i;

        // One light that slides to the open page.
        DrawLight(painter, theme, new Rect(inner.X, top + Anim.Toward("astra.nav", selected) * step, inner.W, theme.NavItemHeight), shell.Area.X);

        for (var i = 0; i < shell.Pages.Count; i++)
        {
            var page = shell.Pages[i];
            var row = new Rect(inner.X, top + i * step, inner.W, theme.NavItemHeight);
            if (shell.Clicked(row, page.Name, out var hovered)) shell.Open(page);
            var lit = page == shell.Page || hovered;
            Neon.PageIcon(painter, page, new Rect(row.X + 18f, row.Center.Y - 11f, 22f, 22f), lit ? theme.Ink : theme.Accent2);
            painter.Text(TextStyle.Body, new Rect(row.X + 56f, row.Y, row.W - 56f, row.H), page.Name, lit ? theme.Ink : theme.Ink2);
        }
    }

    /// <summary>The lit row, and the bright bar at the window's edge (<paramref name="edge"/>) that points to it.</summary>
    public static void DrawLight(Painter painter, Theme theme, Rect row, float edge)
    {
        Neon.Panel(painter, theme, row, 9f, 1f);
        var bar = new Rect(edge + 5f, row.Y - 2f, 4f, row.H + 4f);
        Neon.Glow(painter, bar, theme.Accent, 2f, 1.4f);
        painter.Fill(bar, theme.Accent2, 2f);
    }
}
