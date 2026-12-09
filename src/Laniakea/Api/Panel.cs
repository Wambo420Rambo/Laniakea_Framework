using System.Numerics;
using Laniakea.Panels;

namespace Laniakea;

/// <summary>
/// A themed window on the overlay for a HUD: a radar, a list of keys, a
/// spectator list. Drawn with the same immediate widgets as code pages.
/// While the menu is open the user drags it by its title and resizes it
/// from the corner; where they put it is saved. Made by
/// <see cref="LaniakeaApp{TSettings}.Panels"/>. Safe to change from any thread.
/// </summary>
public sealed class Panel
{
    private readonly Saved<PanelState> _state;

    internal Panel(string name, Action<Ui> draw, Saved<PanelState> state)
    {
        Name = name;
        Draw = draw;
        _state = state;
        WindowId = "##panel." + name;
        DragId = "##panel.drag." + name;
        SizeId = "##panel.size." + name;
        CloseId = "##panel.close." + name;
    }

    /// <summary>Its title, also the key it is saved under.</summary>
    public string Name { get; }

    internal Action<Ui> Draw { get; }
    internal string WindowId { get; }
    internal string DragId { get; }
    internal string SizeId { get; }
    internal string CloseId { get; }
    internal Ui? Ui { get; set; }

    internal PanelState State
    {
        get => _state.Value;
        set => _state.Value = value;
    }

    // Read-modify-write of the saved record under its lock: two setters can't overwrite each other's field.
    private void Update(Func<PanelState, PanelState> change) => _state.Update(change);

    /// <summary>
    /// Applies the fields the menu changed this frame on top of the live state,
    /// so a Visible/Position set from another thread is not lost. The callback is
    /// static: a per-frame closure would allocate on every panel.
    /// </summary>
    internal void Merge(PanelState initial, PanelState changed) =>
        _state.Update((Initial: initial, Changed: changed), static (current, pair) => current with
        {
            X = pair.Changed.X != pair.Initial.X ? pair.Changed.X : current.X,
            Y = pair.Changed.Y != pair.Initial.Y ? pair.Changed.Y : current.Y,
            W = pair.Changed.W != pair.Initial.W ? pair.Changed.W : current.W,
            H = pair.Changed.H != pair.Initial.H ? pair.Changed.H : current.H,
            Locked = pair.Changed.Locked != pair.Initial.Locked ? pair.Changed.Locked : current.Locked,
            Visible = pair.Changed.Visible != pair.Initial.Visible ? pair.Changed.Visible : current.Visible,
            Moved = pair.Changed.Moved != pair.Initial.Moved ? pair.Changed.Moved : current.Moved,
        });

    /// <summary>
    /// Shown at all (saved). Showing a hidden panel brings it to the front.
    /// The user can only hide it with its ✕ when <see cref="Closable"/>.
    /// </summary>
    public bool Visible
    {
        get => State.Visible;
        set => Update(state =>
        {
            if (value && !state.Visible) Raise = true;
            return state with { Visible = value };
        });
    }

    /// <summary>Shows a ✕ in the title bar while the menu is open; clicking it hides the panel and calls <see cref="Closed"/>.</summary>
    public bool Closable { get; set; }

    /// <summary>Called after the user closed it with its ✕ (to turn off the row that shows it, say).</summary>
    public Action? Closed { get; set; }

    /// <summary>Puts it in front of the menu and the other panels (also what a click on it does).</summary>
    public void BringToFront() => Raise = true;

    internal volatile bool Raise;

    /// <summary>Can't be dragged or resized (saved).</summary>
    public bool Locked
    {
        get => State.Locked;
        set => Update(state => state with { Locked = value });
    }

    /// <summary>Top-left corner, in overlay pixels (saved).</summary>
    public Vector2 Position
    {
        get => new(State.X, State.Y);
        set => Update(state => state with { X = value.X, Y = value.Y });
    }

    /// <summary>Width and height, in overlay pixels (saved).</summary>
    public Vector2 Size
    {
        get => new(State.W, State.H);
        set => Update(state => state with { W = MathF.Max(40f, value.X), H = MathF.Max(24f, value.Y) });
    }

    /// <summary>Also shown while the menu is closed, like a HUD. Off: only with the menu.</summary>
    public bool ShowsWhenClosed { get; set; }

    /// <summary>
    /// While the menu is closed, clicks go through it to the game (the
    /// default). Off: its widgets stay clickable, and the game gets no clicks
    /// over it.
    /// </summary>
    public bool ClickThrough { get; set; } = true;

    /// <summary>Draws the title bar (the part it is dragged by). Without it the top edge drags while the menu is open.</summary>
    public bool ShowTitle { get; set; } = true;

    /// <summary>The user can resize it from its bottom-right corner while the menu is open.</summary>
    public bool Resizable { get; set; } = true;

    /// <summary>
    /// While the menu is closed, still draw the box and title (the default).
    /// Off: only what the panel draws shows over the game, and the box comes
    /// back when the menu opens so the user can move it (a radar that is just its circle).
    /// </summary>
    public bool FrameWhenClosed { get; set; } = true;

    /// <summary>Draws a background and border. Off for a panel that draws everything itself.</summary>
    public bool Background { get; set; } = true;
}
