using Laniakea.Host;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Shell;

// The developer's own sidebar or layout (LaniakeaOptions.DrawSidebar, DrawLayout), and the standard parts they can place.
internal sealed partial class MenuWindow
{
    [Flags]
    private enum Part { None = 0, Sidebar = 1, TopBar = 2, Page = 4, Search = 8 }

    private readonly Action<MenuShell>? _customSidebar;
    private readonly Action<MenuShell>? _customLayout;
    private readonly MenuShell _shell;
    private readonly Dictionary<string, Ui> _widgets = [];
    private Page[]? _handlesOf;
    private IReadOnlyList<MenuPage> _handles = [];
    private Part _drawn;
    private bool _inLayout;
    private bool _shellFailed; // the developer's drawing threw: the standard frame stands in until the menu is opened again
    private bool _hideRequested;

    internal Theme CurrentTheme => _theme;

    internal Page CurrentPage => _page;

    internal bool Blocked => _interaction.PopupOpen;

    private bool UsesLayout => _customLayout is not null && !_shellFailed;

    /// <summary>The pages as the developer sees them; the list is made again only when a page was added or removed.</summary>
    internal IReadOnlyList<MenuPage> PageHandles
    {
        get
        {
            var pages = _model.Pages;
            if (ReferenceEquals(pages, _handlesOf)) return _handles;
            _handlesOf = (Page[])pages;
            return _handles = [.. pages.Select(page => page.Handle)];
        }
    }

    internal void RequestHide() => _hideRequested = true;

    internal void RequestUnload() => UnloadRequested = true;

    // Runs the developer's drawing. An error is reported, and the user gets the standard frame back instead of a menu without navigation.
    private void RunShell(Painter p, Rect window, Rect area, Action<MenuShell> draw, string where)
    {
        var clips = p.ClipDepth;
        _shell.Begin(p, window, area);
        _inLayout = ReferenceEquals(draw, _customLayout);
        try
        {
            draw(_shell);
        }
        catch (Exception error)
        {
            _shellFailed = true;
            Faults.Report(where, error);
        }
        finally
        {
            // A callback may leave a clip open, also when it returns normally: never let it clip the rest of the menu.
            p.PopClipsTo(clips);
            _inLayout = false;
            _shell.End();
        }
    }

    internal void DrawWidgets(Painter p, string id, Rect area, Action<Ui> body)
    {
        if (area.W < 1f || area.H < 1f) return;
        if (!_widgets.TryGetValue(id, out var ui))
            _widgets[id] = ui = new Ui(_skin, _interaction, "shell." + id);
        p.PushClip(area);
        try
        {
            ui.Begin(p, area, area);
            Faults.Body(p, body, ui, "Widgets", id);
            ui.End(area);
        }
        finally
        {
            p.PopClip();
        }
    }

    internal bool DrawSearch(Painter p, Rect field, Rect results)
    {
        Once(Part.Search, "The search");
        var active = _sidebar.DrawSearch(p, field, results, out var jump);
        if (jump is not null) Jump(jump);
        return active;
    }

    internal void DrawStandardSidebar(Painter p, Rect area)
    {
        Once(Part.Sidebar, "The sidebar");
        if (_searchInSidebar) Once(Part.Search, "The search");
        if (_sidebar.Draw(p, area, ref _page, out var jump)) UnloadRequested = true;
        if (jump is not null) Jump(jump);
    }

    internal void DrawStandardTopBar(Painter p, Rect area)
    {
        OnlyInLayout("DrawTopBar");
        Once(Part.TopBar, "The top bar");
        DrawTopBar(p, area);
    }

    internal void DrawStandardPage(Painter p, Rect area)
    {
        OnlyInLayout("DrawPage");
        Once(Part.Page, "The page");
        _pageView.Draw(p, area, _page, _tabs.GetValueOrDefault(_page.Name));
    }

    private void DrawTopBar(Painter p, Rect area)
    {
        var tab = _tabs.GetValueOrDefault(_page.Name);
        if (_topBar.Draw(p, area, _page, ref tab, _interaction.PopupOpen)) _hideRequested = true;
        _tabs[_page.Name] = tab;
    }

    private void Jump(SearchResult jump)
    {
        _page = jump.Page;
        if (jump.Section is not { } section) return;
        if (section.Tab is { } tab) _tabs[_page.Name] = tab;
        section.Collapsed = false;
        if (jump.Row?.Parent is { } parent) parent.Expanded = true;
        _pageView.Reveal(section, jump.Row);
    }

    // Two copies of one part would share their ImGui ids, and neither would work.
    private void Once(Part part, string name)
    {
        if ((_drawn & part) != 0) throw new InvalidOperationException($"{name} was already drawn this frame: it can be in the menu only once.");
        _drawn |= part;
    }

    private void OnlyInLayout(string method)
    {
        if (!_inLayout)
            throw new InvalidOperationException($"{method} only works in LaniakeaOptions.DrawLayout. With DrawSidebar, Laniakea UI draws the top bar and the page.");
    }
}
