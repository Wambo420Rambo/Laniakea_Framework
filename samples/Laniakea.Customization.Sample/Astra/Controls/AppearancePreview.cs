using System.Numerics;
using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra.Controls;

/// <summary>Shows a small copy of the window: <c>[AppearancePreview] public SidebarArtwork Preview => Artwork;</c>.</summary>
public sealed class AppearancePreviewAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute<AppearancePreviewControl>(line, file);

/// <summary>
/// A view, not an input: it only reads. The artwork comes in as the value; accent, opacity,
/// row spacing and motion are already in the theme, the same one the real window uses.
/// </summary>
public sealed class AppearancePreviewControl : Control<SidebarArtwork>
{
    private const int Rows = 3;

    public override bool Wide => true;
    public override bool Saved => false;
    public override bool ReadOnly => true; // allows a get-only property

    public override float Height(Theme theme) => 462f;

    public override void Draw(ControlContext context, ref SidebarArtwork value)
    {
        // The window, only smaller: the same scene, shade and light.
        var (theme, painter, window) = (context.Theme, context.Painter, context.Bounds);
        AstraScene.Draw(painter, theme, window, value, 10f);
        var sidebar = window with { W = window.W * 0.4f };
        AstraSidebar.DrawShade(painter, theme, sidebar, 10f);
        DrawNavigation(context, sidebar);
        DrawPage(painter, theme, new Rect(window.Right - window.W * 0.3f, window.Y + 18f, window.W * 0.3f - 14f, window.H - 36f));
        painter.Border(window, theme.AccentLine, 10f);
    }

    private static void DrawNavigation(ControlContext context, Rect sidebar)
    {
        var (theme, painter) = (context.Theme, context.Painter);
        AstraScene.Star(painter, new Vector2(sidebar.X + 28f, sidebar.Y + 34f), 13f, theme.Accent2);
        painter.Fill(new Rect(sidebar.X + 48f, sidebar.Y + 30f, 58f, 8f), theme.Ink, 4f);

        // The light moves on every 1.5 seconds: it slides with Motion effects on, and jumps with them off.
        var step = theme.NavItemHeight + theme.NavItemGap;
        var selected = (int)(Environment.TickCount64 / 1500 % Rows);
        var row = new Rect(sidebar.X + 16f, sidebar.Y + 72f, sidebar.W - 26f, theme.NavItemHeight);
        AstraSidebar.DrawLight(painter, theme, row with { Y = row.Y + Anim.Toward(context.Id + ".slide", selected) * step }, sidebar.X);
        for (var i = 0; i < Rows; i++)
            painter.Fill(new Rect(row.X + 14f, row.Y + i * step + row.H * 0.5f - 3f, row.W * (0.66f - i * 0.1f), 6f), i == selected ? theme.Ink : theme.Ink2, 3f);
    }

    private static void DrawPage(Painter painter, Theme theme, Rect page)
    {
        var height = (page.H - 20f) / 3f;
        for (var i = 0; i < 3; i++)
            Neon.Panel(painter, theme, new Rect(page.X, page.Y + i * (height + 10f), page.W, height), 7f, i == 0 ? 0.7f : 0f);
    }
}
