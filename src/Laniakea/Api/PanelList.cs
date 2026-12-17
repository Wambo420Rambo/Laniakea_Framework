using System.Numerics;
using Laniakea.Panels;

namespace Laniakea;

/// <summary>
/// The app's panels. Reach it through <see cref="LaniakeaApp{TSettings}.Panels"/>.
/// <code>var radar = menu.Panels.Add("Radar", ui => DrawRadar(ui), new(20, 200), new(220, 220));
/// radar.ShowsWhenClosed = true;</code>
/// </summary>
public sealed class PanelList
{
    private readonly Persistence.SavedValues _values;
    private readonly Dictionary<string, Panel> _panels = new(StringComparer.OrdinalIgnoreCase);
    private volatile Panel[] _ordered = [];

    private static readonly string[] ReservedNames = ["Watermark", "Notifications"];

    internal PanelList(Persistence.SavedValues values) => _values = values;

    /// <summary>
    /// Adds a panel that <paramref name="draw"/> fills every frame. It starts at
    /// <paramref name="position"/> with <paramref name="size"/> until the user moves it.
    /// </summary>
    /// <exception cref="ArgumentException">There is already a panel with that name.</exception>
    public Panel Add(string name, Action<Ui> draw, Vector2? position = null, Vector2? size = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(draw);
        if (ReservedNames.FirstOrDefault(reserved => reserved.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)) is { } clash)
            throw new ArgumentException(
                $"\"{name}\" is reserved for a built-in {clash} panel. Choose another panel name.", nameof(name));
        var start = position ?? new Vector2(40f, 120f);
        var area = size ?? new Vector2(240f, 160f);
        var state = _values.Get("panel." + name, new PanelState(start.X, start.Y, area.X, area.Y));
        var panel = new Panel(name, draw, state);
        lock (_panels)
        {
            if (!_panels.TryAdd(name, panel))
                throw new ArgumentException($"There is already a panel called \"{name}\".", nameof(name));
            _ordered = [.. _ordered, panel];
        }
        return panel;
    }

    /// <summary>Removes a panel. Where it was stays saved, for when it is added again.</summary>
    public void Remove(string name)
    {
        lock (_panels)
        {
            if (!_panels.Remove(name, out var panel)) return;
            _ordered = [.. _ordered.Where(other => !ReferenceEquals(other, panel))];
        }
    }

    /// <summary>The panel called <paramref name="name"/>, or null.</summary>
    public Panel? this[string name]
    {
        get { lock (_panels) return _panels.GetValueOrDefault(name); }
    }

    /// <summary>Every panel's name, in the order they were added (later ones draw on top).</summary>
    public IReadOnlyList<string> Names => _ordered.Select(panel => panel.Name).ToList();

    /// <summary>Every panel, for drawing: an array swapped whole, so reading it needs no lock.</summary>
    internal Panel[] All => _ordered;

    /// <summary>Dialogs waiting to be shown (<see cref="LaniakeaApp{TSettings}.Confirm"/>).</summary>
    internal Panels.Modals Modals { get; } = new();
}
