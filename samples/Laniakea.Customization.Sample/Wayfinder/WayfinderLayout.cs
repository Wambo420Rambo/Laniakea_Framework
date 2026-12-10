using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder;

/// <summary>
/// The whole window, handed to <see cref="LaniakeaOptions.DrawLayout"/>: sidebar, tabs with the search, the page,
/// and a bar with Apply and Cancel under the pages that have settings.
/// </summary>
public sealed partial class WayfinderLayout(WayfinderSettings settings)
{
    private const float Margin = 14f;
    private const float SearchWidth = 176f;
    private const float CloseSize = 34f;
    private const float BarHeight = 48f;

    private MenuShell? _shell;
    private Rect _page;

    /// <summary>Set once the menu exists: the layout has to be made before it.</summary>
    public KeptSettings? Kept { get; set; }

    public void Draw(MenuShell shell)
    {
        var (theme, painter, window) = (shell.Theme, shell.Painter, shell.Area);
        _shell = shell;
        var sidebar = window with { W = theme.SidebarWidth };

        painter.Fill(window, theme.Base, theme.WindowRadius);
        if (!settings.HighContrast) // a picture behind the text would work against it
        {
            SamplePictures.Cover(painter, SamplePictures.WayfinderBackground, window, theme.WindowRadius);
            SamplePictures.Stand(painter, SamplePictures.WayfinderCharacter, new Vector2(sidebar.X + 142f, window.Bottom - 22f), 256f);
        }
        WayfinderSidebar.Draw(shell, sidebar);

        var content = new Rect(sidebar.Right, window.Y + Margin, window.Right - Margin - sidebar.Right, window.H - Margin * 2f);
        // As wide as the cards below; only the bar at the bottom sticks out, around the page's own line.
        var tabs = new Rect(content.X + theme.WorkspacePaddingX, content.Y, content.W - theme.WorkspacePaddingX * 2f, theme.TopBarHeight);
        Neon.Panel(painter, theme, tabs, theme.CardRadius);
        var close = new Rect(tabs.Right - CloseSize - 11f, tabs.Y + 11f, CloseSize, CloseSize);
        if (shell.Clicked(close, "close", out var hovered)) shell.Hide();
        Neon.Close(painter, theme, close, hovered);
        var field = new Rect(close.X - 10f - SearchWidth, close.Y, SearchWidth, CloseSize);
        DrawTabs(shell, tabs with { W = field.X - 8f - tabs.X });

        _page = content with { Y = tabs.Bottom, H = content.Bottom - tabs.Bottom };
        var results = new Rect(tabs.X, tabs.Bottom + 12f, tabs.W, _page.H - 12f);

        if (shell.Page.Name is "Gameplay" or "World & HUD" or "Controls")
            DrawBar(shell, new Rect(content.X, content.Bottom - BarHeight, content.W, BarHeight));

        // While something is typed, the matches take the page's place.
        if (!shell.DrawSearch(field, results)) shell.DrawPage(_page);
        painter.Border(window, theme.AccentLine, theme.WindowRadius, 1.4f);
    }

    /// <summary>
    /// A click on something a code page drew with the painter. <see cref="Ui"/> has no such method, but the
    /// pages are drawn inside <see cref="MenuShell.DrawPage"/>, where the shell's own one works.
    /// </summary>
    public bool Clicked(Rect area, string id, out bool hovered)
    {
        hovered = false;
        var visible = area.Intersect(_page); // a page that scrolls can't be clicked through the tabs
        return _shell is not null && !visible.IsEmpty && _shell.Clicked(visible, id, out hovered);
    }

    // The same pages as the sidebar, as wide as their names.
    private static void DrawTabs(MenuShell shell, Rect area)
    {
        var (theme, painter, pages) = (shell.Theme, shell.Painter, shell.Pages);
        var text = 0f;
        foreach (var page in pages) text += Painter.Measure(TextStyle.Body, page.Name).X;
        var extra = (area.W - text) / pages.Count; // what is left goes around the names

        var x = area.X;
        for (var i = 0; i < pages.Count; i++)
        {
            var tab = new Rect(x, area.Y, Painter.Measure(TextStyle.Body, pages[i].Name).X + extra, area.H);
            x = tab.Right;
            if (shell.Clicked(tab, TabIds[Math.Min(i, TabIds.Length - 1)], out var hovered)) shell.Open(pages[i]);

            var on = Anim.Toward(TabIds[Math.Min(i, TabIds.Length - 1)], pages[i] == shell.Page ? 1f : 0f);
            if (on > 0.01f)
            {
                var (low, high) = (Painter.WithAlpha(theme.Accent, 0.5f * on), Painter.WithAlpha(theme.Accent, 0.06f * on));
                painter.GradientFill(tab.Inset(1.5f), high, high, low, low);
                var line = new Rect(tab.X + 2f, tab.Bottom - 3f, tab.W - 4f, 3f);
                Neon.Glow(painter, line, theme.Accent, 1.5f, on);
                painter.Fill(line, Painter.WithAlpha(theme.Accent2, on), 1.5f);
            }
            var ink = pages[i] == shell.Page || hovered ? theme.Ink : theme.Ink2;
            var left = tab.X + (extra - 22f) * 0.5f;
            painter.Icon(pages[i].Icon, new Rect(left, tab.Center.Y - 8f, 16f, 16f), pages[i] == shell.Page ? theme.Accent2 : ink);
            painter.Text(TextStyle.Body, new Rect(left + 22f, tab.Y, tab.W, tab.H), pages[i].Name, ink);
        }
    }

    private static readonly string[] TabIds = ["tab0", "tab1", "tab2", "tab3", "tab4", "tab5", "tab6"];

    // Laniakea UI's own "Saved … Reset" line ends up in the left half of this bar: the page reaches down to its lower edge.
    private void DrawBar(MenuShell shell, Rect bar)
    {
        var (theme, painter) = (shell.Theme, shell.Painter);
        Neon.Panel(painter, theme, bar, theme.CardRadius);
        if (Kept is null) return;

        var cancel = new Rect(bar.Right - 118f, bar.Y + 7f, 110f, bar.H - 14f);
        var apply = new Rect(cancel.X - 160f, cancel.Y, 150f, cancel.H);
        var ready = Kept.Differs;
        var fade = painter.Faded(ready ? 1f : 0.45f);
        var applied = shell.Clicked(apply, "apply", out var overApply) && ready;
        var cancelled = shell.Clicked(cancel, "cancel", out var overCancel) && ready;
        Neon.Button(fade, theme, apply, "Apply changes", theme.Accent, main: true, overApply && ready);
        Neon.Button(fade, theme, cancel, "Cancel", theme.Accent, main: false, overCancel && ready);

        if (applied)
        {
            Kept.Keep();
            LaniakeaMenu.Notify("Changes applied", NoticeKind.Success);
        }
        else if (cancelled)
        {
            Kept.BringBack();
            LaniakeaMenu.Notify("Back to the last applied settings");
        }
    }
}
