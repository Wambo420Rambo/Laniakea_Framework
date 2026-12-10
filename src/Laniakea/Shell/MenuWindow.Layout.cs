using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Shell;

// Where the parts go: the standard layout, or the developer's.
internal sealed partial class MenuWindow
{
    private void DrawStandardLayout(Painter p, Rect window, Vector2 display)
    {
        var pages = PagesArea(window);
        var bar = pages with { H = _theme.TopBarHeight };

        // Behind the pages only: the sidebar has its own colour and opacity.
        p.Fill(pages, _theme.Base, _theme.WindowRadius, Corners.Right);
        if (DrawBackground(p, window))
            // Keeps the breadcrumb and page title readable on a busy picture.
            p.Fill(bar, _theme.Surface, _theme.WindowRadius, Corners.TopRight);

        var sidebar = window with { W = _theme.SidebarWidth };
        if (_customSidebar is not null && !_shellFailed)
        {
            _sidebar.DrawBackground(p, sidebar);
            RunShell(p, window, sidebar, _customSidebar, "DrawSidebar");
        }
        else
        {
            DrawStandardSidebar(p, sidebar);
        }

        _pageView.Draw(p, new Rect(pages.X, bar.Bottom, pages.W, window.H - bar.H), _page, _tabs.GetValueOrDefault(_page.Name));
        p.Border(window, _theme.Line, _theme.WindowRadius);
        Resize(p, window, display);

        // Last, so the X still works while a popup is open.
        DrawTopBar(p, bar);
    }

    private void DrawCustomLayout(Painter p, Rect window, Vector2 display)
    {
        p.Fill(window, _theme.Base, _theme.WindowRadius);
        DrawBackground(p, window);
        RunShell(p, window, window, _customLayout!, "DrawLayout");
        p.Border(window, _theme.Line, _theme.WindowRadius);
        Resize(p, window, display);
    }
}
