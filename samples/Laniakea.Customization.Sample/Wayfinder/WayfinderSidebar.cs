using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder;

/// <summary>The wordmark and the seven pages, on a shade that lets the traveller behind it show through.</summary>
public static class WayfinderSidebar
{
    private const float NavigationTop = 132f;

    public static void Draw(MenuShell shell, Rect area)
    {
        var (theme, painter) = (shell.Theme, shell.Painter);
        var shade = new Rect(area.X, area.Y, area.W * 0.72f, area.H);
        painter.VerticalGradientLeftRounded(shade, theme.SidebarTop, theme.Sidebar, theme.SidebarBottom, theme.WindowRadius, 0.5f);
        var fade = new Rect(shade.Right, area.Y, area.W - shade.W, area.H * 0.5f);
        var clear = Painter.WithAlpha(theme.Sidebar, 0f);
        painter.GradientFill(fade, theme.SidebarTop, clear, clear, theme.Sidebar);
        painter.GradientFill(fade with { Y = fade.Bottom }, theme.Sidebar, clear, clear, theme.SidebarBottom);

        WayfinderShapes.Rose(painter, theme, new Vector2(area.X + 40f, area.Y + 62f), 27f, heading: 0f);
        painter.Text(TextStyle.Title, new Rect(area.X + 70f, area.Y + 36f, 160f, 36f), shell.Title, theme.Ink);
        painter.Text(TextStyle.Caption, new Rect(area.X + 73f, area.Y + 72f, 160f, 18f), "COMPLEX UI", theme.Accent);

        DrawNavigation(shell, new Rect(area.X + theme.SidebarPadding, area.Y + NavigationTop, area.W - theme.SidebarPadding * 2f, area.H));

        var footer = new Rect(area.X + theme.SidebarPadding + 8f, area.Bottom - 46f, area.W, 24f);
        painter.Text(TextStyle.Caption, footer, "///", theme.Accent);
        painter.Text(TextStyle.Caption, footer with { X = footer.X + 24f }, "Offline demo", theme.Ink2);
    }

    private static void DrawNavigation(MenuShell shell, Rect area)
    {
        var (theme, painter, pages) = (shell.Theme, shell.Painter, shell.Pages);
        var step = theme.NavItemHeight + theme.NavItemGap;
        var selected = 0;
        for (var i = 0; i < pages.Count; i++)
            if (pages[i] == shell.Page) selected = i;
        Neon.Panel(painter, theme, new Rect(area.X, area.Y + Anim.Toward("wayfinder.nav", selected) * step, area.W, theme.NavItemHeight), 14f, 1f);

        for (var i = 0; i < pages.Count; i++)
        {
            var row = new Rect(area.X, area.Y + i * step, area.W, theme.NavItemHeight);
            if (shell.Clicked(row, pages[i].Name, out var hovered)) shell.Open(pages[i]);
            var ink = pages[i] == shell.Page || hovered ? theme.Ink : theme.Ink2;
            Neon.PageIcon(painter, pages[i], new Rect(row.X + 16f, row.Center.Y - 10f, 20f, 20f), pages[i] == shell.Page ? theme.Accent2 : ink);
            painter.Text(TextStyle.Body, new Rect(row.X + 50f, row.Y, row.W - 50f, row.H), pages[i].Name, ink);
        }
    }
}
