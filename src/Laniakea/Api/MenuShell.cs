using Laniakea.Rendering;
using Laniakea.Shell;

namespace Laniakea;

/// <summary>
/// The menu's frame, handed to your own sidebar (<see cref="LaniakeaOptions.DrawSidebar"/>)
/// or your own layout (<see cref="LaniakeaOptions.DrawLayout"/>) every frame the menu is open.
/// You draw and place things; Laniakea UI keeps the pages, controls, saving, undo,
/// configs, popups, window dragging and resizing.
/// <code>DrawSidebar = shell =>
/// {
///     var row = new Rect(shell.Area.X + 12, shell.Area.Y + 60, shell.Area.W - 24, 32);
///     foreach (var page in shell.Pages)
///     {
///         if (shell.Clicked(row, page.Name, out var hovered)) shell.Open(page);
///         shell.Painter.Text(TextStyle.Body, row, page.Name,
///             page == shell.Page ? shell.Theme.Accent : hovered ? shell.Theme.Ink : shell.Theme.Ink2);
///         row = row with { Y = row.Bottom + 4 };
///     }
/// }</code>
/// Use it only inside the callback, on the menu's thread. Coordinates are layout
/// pixels: the UI scale is applied for you.
/// </summary>
public sealed class MenuShell
{
    private readonly MenuWindow _window;
    private readonly Dictionary<string, string> _ids = [];
    private Painter _painter;
    private Rect _area;
    private Rect _bounds;
    private bool _drawing;

    internal MenuShell(MenuWindow window, string title) => (_window, Title) = (window, title);

    internal void Begin(Painter painter, Rect window, Rect area) =>
        (_painter, _bounds, _area, _drawing) = (painter, window, area, true);

    internal void End() => _drawing = false;

    /// <summary>The app's name (<see cref="LaniakeaOptions.Title"/>).</summary>
    public string Title { get; }

    /// <summary>The theme to draw with: the app's, with the user's choices from the Theme page.</summary>
    public Theme Theme => _window.CurrentTheme;

    /// <summary>Draws shapes, text, icons and pictures.</summary>
    public Painter Painter => Drawing(_painter);

    /// <summary>The part that is yours: the sidebar in <c>DrawSidebar</c>, the whole window in <c>DrawLayout</c>.</summary>
    public Rect Area => Drawing(_area);

    /// <summary>The whole menu window.</summary>
    public Rect Window => Drawing(_bounds);

    /// <summary>Every page in menu order: yours, code pages, then Laniakea UI's own (Configs, Theme).</summary>
    public IReadOnlyList<MenuPage> Pages => _window.PageHandles;

    /// <summary>The open page.</summary>
    public MenuPage Page => _window.CurrentPage.Handle;

    /// <summary>The open tab of <see cref="Page"/>, or null when it has no tabs.</summary>
    public string? Tab => _window.CurrentTab ?? (Page.Tabs.Count > 0 ? Page.Tabs[0] : null);

    /// <summary>
    /// Opens <paramref name="page"/>, on <paramref name="tab"/> if given (else on the tab it was left on).
    /// The tab is found as by <c>ShowPage</c>: its exact name first, else the one tab that differs only in capitalization.
    /// </summary>
    /// <exception cref="ArgumentException">The page does not belong to this menu, has no tab with that name, or two tabs match it.</exception>
    /// <exception cref="InvalidOperationException">Called outside the callback.</exception>
    public void Open(MenuPage page, string? tab = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        _ = Drawing(_area); // the shell only works while the menu draws
        if (!_window.PageHandles.Contains(page))
            throw new ArgumentException("The page does not belong to this menu.", nameof(page));
        _window.ShowPage(page.Source, tab is null ? null : LaniakeaApp<object>.ResolveTab(page.Source, tab));
    }

    /// <summary>
    /// True on the frame the left button goes down over <paramref name="area"/>. Shows the hand
    /// cursor while hovered, and ignores the mouse while a popup is open.
    /// </summary>
    /// <param name="area">Where it can be clicked.</param>
    /// <param name="id">Tells it apart from your other clickable areas: use each one once a frame.</param>
    /// <param name="hovered">The mouse is over it.</param>
    public bool Clicked(Rect area, string id, out bool hovered)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        var visible = Window;
        hovered = false;
        if (_window.Blocked) return false;
        if (!_ids.TryGetValue(id, out var full)) _ids[id] = full = "##shell:" + id;
        var clicked = Interact.Clicked(full, area, visible, out hovered);
        if (hovered) Interact.HandCursor();
        return clicked;
    }

    /// <summary>Fills <paramref name="area"/> with the same widgets a code page has (<see cref="Ui"/>), cut off at its edges.</summary>
    /// <param name="id">Names the place: its widgets keep their state under it.</param>
    /// <param name="area">Where the widgets go.</param>
    /// <param name="body">Draws them.</param>
    public void Widgets(string id, Rect area, Action<Ui> body)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentNullException.ThrowIfNull(body);
        _window.DrawWidgets(Painter, id, area, body);
    }

    /// <summary>
    /// Draws Laniakea UI's search (Ctrl+K). While something is typed, the matches fill
    /// <paramref name="results"/> and it returns true: leave your page list out then.
    /// </summary>
    /// <exception cref="InvalidOperationException">The search was already drawn this frame (the standard sidebar has one).</exception>
    public bool DrawSearch(Rect field, Rect results) => _window.DrawSearch(Painter, field, results);

    /// <summary>Draws Laniakea UI's own sidebar in <paramref name="area"/>. Its outer corners are rounded for the window's left edge.</summary>
    /// <exception cref="InvalidOperationException">It was already drawn this frame.</exception>
    public void DrawSidebar(Rect area) => _window.DrawStandardSidebar(Painter, area);

    /// <summary>Draws Laniakea UI's own top bar in <paramref name="area"/>: breadcrumb, title, tabs and the X. Only in <c>DrawLayout</c>.</summary>
    /// <exception cref="InvalidOperationException">It was already drawn this frame.</exception>
    public void DrawTopBar(Rect area) => _window.DrawStandardTopBar(Painter, area);

    /// <summary>
    /// Draws the open page in <paramref name="area"/>: its cards and controls, or your code page. It scrolls
    /// when it doesn't fit. Only in <c>DrawLayout</c>; with your own sidebar Laniakea UI does it.
    /// </summary>
    /// <exception cref="InvalidOperationException">It was already drawn this frame.</exception>
    public void DrawPage(Rect area) => _window.DrawStandardPage(Painter, area);

    /// <summary>Closes the menu, like the X. The menu key opens it again.</summary>
    public void Hide() => _window.RequestHide();

    /// <summary>Closes the whole app at once, like a confirmed Exit app. Ask the user first.</summary>
    public void Unload() => _window.RequestUnload();

    private T Drawing<T>(T value) => _drawing
        ? value
        : throw new InvalidOperationException("A MenuShell only works inside DrawSidebar or DrawLayout, while the menu draws.");
}
