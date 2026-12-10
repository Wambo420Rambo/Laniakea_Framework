using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra;

/// <summary>
/// The whole window, handed to <see cref="LaniakeaOptions.DrawLayout"/>: picture, sidebar, header card and
/// the place where Laniakea UI draws the open page. It runs every frame the menu is open.
/// </summary>
public sealed class AstraLayout(Appearance look)
{
    private const float ArtworkWidth = 206f; // left free between sidebar and page, for the character
    private const float Margin = 18f;
    private const float HeaderHeight = 78f;
    private const float CloseSize = 36f;

    private readonly AstraSidebar _sidebar = new();

    public void Draw(MenuShell shell)
    {
        var (theme, painter, window) = (shell.Theme, shell.Painter, shell.Area);
        AstraScene.Draw(painter, theme, window, look.Artwork, theme.WindowRadius);
        _sidebar.Draw(shell, window with { W = theme.SidebarWidth });

        var x = window.X + theme.SidebarWidth + ArtworkWidth;
        var header = new Rect(x, window.Y + Margin, window.Right - Margin * 1.6f - CloseSize - x, HeaderHeight);
        DrawHeader(painter, theme, header, shell.Page);

        var close = new Rect(window.Right - Margin - CloseSize, header.Y, CloseSize, CloseSize);
        if (shell.Clicked(close, "close", out var hovered)) shell.Hide();
        Neon.Close(painter, theme, close, hovered);

        // Glass behind Laniakea UI's "Saved … Reset" line, which it always draws under the left column.
        Neon.Panel(painter, theme, new Rect(x - 10f, window.Bottom - 53f, theme.LeftColumnWidth + 20f, 43f), theme.CardRadius);

        // The page keeps its controls, scrolling, saving and undo: only its place is chosen here.
        shell.DrawPage(new Rect(x, header.Bottom, window.Right - Margin - x, window.Bottom - header.Bottom));
        painter.Border(window, theme.AccentLine, theme.WindowRadius, 1.4f);
    }

    private static void DrawHeader(Painter painter, Theme theme, Rect card, MenuPage page)
    {
        Neon.Panel(painter, theme, card, theme.CardRadius);
        Neon.PageIcon(painter, page, new Rect(card.X + 20f, card.Center.Y - 17f, 34f, 34f), theme.Accent2);
        var (title, subtitle) = TextOf(page);
        painter.TextAt(new Vector2(card.X + 72f, card.Y + 15f), title, theme.Ink, 25f, outline: false);
        painter.Text(TextStyle.Caption, new Rect(card.X + 72f, card.Y + 45f, 300f, 20f), subtitle, theme.Ink2);

        var face = new Vector2(card.Right - 160f, card.Center.Y);
        AstraScene.Portrait(painter, theme, face, 27f);
        painter.Text(TextStyle.Body, new Rect(face.X + 42f, card.Y + 17f, 120f, 22f), "Operator", theme.Ink);
        painter.Text(TextStyle.Caption, new Rect(face.X + 42f, card.Y + 40f, 120f, 20f), "Offline demo", theme.Accent2);
    }

    private static (string Title, string Subtitle) TextOf(MenuPage page) => page.Name switch
    {
        "Overview" => ("Operator overview", "Who you are and what you carry."),
        "Loadout" => ("Loadout", "Pick a preset or fill the slots yourself."),
        _ => (page.Name, "Make the menu your own."),
    };
}
