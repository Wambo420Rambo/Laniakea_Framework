namespace Laniakea;

/// <summary>
/// Pages made from code, next to the ones made from attributes. Reach it through
/// <see cref="LaniakeaApp{TSettings}.Pages"/>. Safe from any thread: while the menu
/// runs, changes are applied between frames.
/// <code>menu.Pages.Add("Playground", ui => ui.Toggle("God mode", ref godMode), Icon.Bolt);</code>
/// </summary>
public sealed class PageList
{
    private readonly Model.MenuModel _model;
    private readonly Action<Action> _onMenuThread;
    private readonly HashSet<string> _adding = new(StringComparer.OrdinalIgnoreCase); // queued, not yet on the menu
    private readonly Dictionary<string, int> _removing = new(StringComparer.OrdinalIgnoreCase); // queued removals per name

    internal PageList(Model.MenuModel model, Action<Action> onMenuThread)
    {
        _model = model;
        _onMenuThread = onMenuThread;
    }

    /// <summary>
    /// Adds a page that <paramref name="draw"/> fills every frame with immediate
    /// widgets (<see cref="Ui"/>). It goes after the attribute pages, under
    /// <paramref name="group"/> in the sidebar (null: no heading).
    /// </summary>
    /// <exception cref="ArgumentException">There is already a page with that name.</exception>
    /// <param name="name">The page's name in the sidebar.</param>
    /// <param name="draw">Fills the page every frame.</param>
    /// <param name="icon">Its icon.</param>
    /// <param name="group">The sidebar heading it goes under, or null.</param>
    /// <param name="iconName">A <see cref="CustomIcons"/> name to draw instead of <paramref name="icon"/>.</param>
    public void Add(string name, Action<Ui> draw, Icon icon = Icon.Sliders, string? group = null, string? iconName = null) =>
        Insert(int.MaxValue, name, draw, icon, group, iconName);

    /// <summary>
    /// Like <see cref="Add"/>, but at a place of your choice: 0 is before your first page, and
    /// the menu opens on the page that is first when it starts. A number past your last page
    /// puts it there, before Laniakea UI's own pages (Configs, Theme).
    /// <code>menu.Pages.Insert(0, "Overview", DrawOverview, Icon.Monitor);</code>
    /// </summary>
    /// <exception cref="ArgumentException">There is already a page with that name.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative.</exception>
    /// <param name="index">How many pages come before it.</param>
    /// <param name="name">The page's name in the sidebar.</param>
    /// <param name="draw">Fills the page every frame.</param>
    /// <param name="icon">Its icon.</param>
    /// <param name="group">The sidebar heading it goes under, or null.</param>
    /// <param name="iconName">A <see cref="CustomIcons"/> name to draw instead of <paramref name="icon"/>.</param>
    public void Insert(int index, string name, Action<Ui> draw, Icon icon = Icon.Sliders, string? group = null, string? iconName = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(draw);
        // Two quick Adds of one name from different threads must not both pass:
        // the check also sees the pages that are queued but not added yet.
        lock (_adding)
        {
            // A page whose removal is already queued (Remove then Add, in that order) counts as gone.
            var onMenu = _model.Pages.Any(page => page.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
                && (page.Custom is null || !_removing.ContainsKey(name)));
            if (_adding.Contains(name) || onMenu)
                throw new ArgumentException($"There is already a page called \"{name}\".", nameof(name));
            _adding.Add(name);
        }

        var page = new Model.Page(name, group, icon, []) { Custom = draw, IconName = iconName };
        _onMenuThread(() =>
        {
            try
            {
                _model.AddPage(page, index);
            }
            finally
            {
                lock (_adding) _adding.Remove(name);
            }
        });
    }

    /// <summary>Removes a page made with <see cref="Add"/>. Pages from attributes stay.</summary>
    public void Remove(string name)
    {
        lock (_adding) _removing[name] = _removing.GetValueOrDefault(name) + 1;
        _onMenuThread(() =>
        {
            lock (_adding)
            {
                try
                {
                    _model.RemovePage(name);
                }
                finally
                {
                    if (--_removing[name] == 0) _removing.Remove(name);
                }
            }
        });
    }

    /// <summary>The names of every page, in sidebar order.</summary>
    public IReadOnlyList<string> Names => _model.Pages.Select(page => page.Name).ToList();
}
