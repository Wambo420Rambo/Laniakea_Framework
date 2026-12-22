namespace Laniakea;

/// <summary>
/// Pages made from code, next to the ones made from attributes. Reach it through
/// <see cref="LaniakeaApp{TSettings}.Pages"/>. Safe from any thread: while the menu
/// runs, changes are applied between frames.
/// <code>menu.Pages.Add("Playground", ui => ui.Toggle("Immortality", ref immortality), Icon.Bolt);</code>
/// </summary>
public sealed class PageList
{
    private readonly Model.MenuModel _model;
    private readonly Action<Action> _onMenuThread;
    private readonly object _gate = new();
    private readonly Queue<Edit> _pending = new();
    private readonly Dictionary<string, (bool Exists, int Count)> _projected = new(StringComparer.OrdinalIgnoreCase);

    private sealed record Edit(string Name, Model.Page? Page, int Index = 0);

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
        var page = new Model.Page(name, group, icon, []) { Custom = draw, IconName = iconName };
        lock (_gate)
        {
            if (_projected.TryGetValue(name, out var projected) ? projected.Exists : Find(name) is not null)
                throw new ArgumentException($"There is already a page called \"{name}\".", nameof(name));
            Enqueue(new Edit(name, page, index));
        }
        // May run inline and take the lifecycle LateGate. Do not hold our gate.
        _onMenuThread(ApplyNext);
    }

    /// <summary>Removes a page made with <see cref="Add"/>. Pages from attributes stay.</summary>
    public void Remove(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (_gate)
        {
            if (!(_projected.TryGetValue(name, out var projected) ? projected.Exists : Find(name)?.Custom is not null))
                return;
            Enqueue(new Edit(name, null));
        }
        _onMenuThread(ApplyNext);
    }

    private Model.Page? Find(string name) =>
        _model.Pages.FirstOrDefault(page => page.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    // Projected presence and FIFO order change in the same critical section.
    private void Enqueue(Edit edit)
    {
        var count = _projected.GetValueOrDefault(edit.Name).Count;
        _pending.Enqueue(edit);
        _projected[edit.Name] = (edit.Page is not null, count + 1);
    }

    // One edit per dispatch: preserve ordering with other menu work and
    // allow the frame's callback budget to apply between these edits too.
    private void ApplyNext()
    {
        lock (_gate)
        {
            if (!_pending.TryDequeue(out var edit)) return;
            try
            {
                if (edit.Page is { } page) _model.AddPage(page, edit.Index);
                else _model.RemovePage(edit.Name);
            }
            finally
            {
                var (exists, count) = _projected[edit.Name];
                if (count == 1) _projected.Remove(edit.Name);
                else _projected[edit.Name] = (exists, count - 1);
            }
        }
    }

    /// <summary>The names of every page, in sidebar order.</summary>
    public IReadOnlyList<string> Names => _model.Pages.Select(page => page.Name).ToList();
}
