using System.Numerics;
using ImGuiNET;
using Laniakea.Input;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// Everything a <see cref="Control{T}"/> needs to draw one row's control:
/// where to draw, how to make areas clickable, a popup on top of the menu,
/// key capture, and a way to report in-place changes.
/// </summary>
public readonly partial struct ControlContext
{
    private readonly Interaction _interaction;
    private readonly Model.Row? _row;

    internal ControlContext(Painter painter, Theme theme, Rect bounds, string id, Interaction interaction, Rect visible,
        string key = "", bool enabled = true, bool fade = true, Model.Row? row = null)
    {
        _row = row;
        Painter = enabled || !fade ? painter : painter.Faded(DisabledOpacity);
        Theme = theme;
        Bounds = bounds;
        Id = id;
        Key = key;
        Enabled = enabled;
        _interaction = interaction;
        VisibleArea = visible;
    }

    internal const float DisabledOpacity = 0.38f;

    /// <summary>The app this control is drawn for, passed down explicitly (F11).</summary>
    internal Host.LaniakeaContext App => _interaction?.Context ?? Host.LaniakeaContext.Current;

    /// <summary>The row's label (a wide control draws its own), or "" outside a row.</summary>
    public string Label => _row?.Label ?? "";

    /// <summary>The member's name (for file names and the like).</summary>
    internal string Key { get; }

    internal bool IsBuiltInRow => _row?.Store == Model.Rows.MenuStore;

    /// <summary>
    /// False while the row is locked by its <c>EnableIf</c>: the painter draws
    /// dimmed and nothing can be clicked or typed in.
    /// </summary>
    public bool Enabled { get; }

    /// <summary>Draws shapes, text and icons. Text uses the theme fonts (<see cref="TextStyle"/>).</summary>
    public Painter Painter { get; }

    /// <summary>The theme to draw with.</summary>
    public Theme Theme { get; }

    /// <summary>The control's area: right side of the row, <see cref="Control.Height"/> tall.</summary>
    public Rect Bounds { get; }

    /// <summary>Id unique to this row.</summary>
    public string Id { get; }

    /// <summary>Mouse position in screen pixels.</summary>
    public Vector2 Mouse => ImGui.GetIO().MousePos;

    // This row's id + a part's name, made once per app.
    private string Join(string part) => App.Id(Id, part);

    internal bool Released(Rect area, out bool hovered, string part = "")
    {
        hovered = false;
        return Enabled && !_interaction.PopupOpen && Interact.Released(Join(part), area, VisibleArea, out hovered);
    }

    // ── Clicks ──────────────────────────────────────────────────────────

    /// <summary>
    /// Makes <paramref name="area"/> clickable. Returns true on the frame the
    /// left mouse button goes down over it. Pass a different
    /// <paramref name="part"/> for each clickable area of one control.
    /// Nothing under an open popup can be clicked.
    /// </summary>
    public bool Clicked(Rect area, out bool hovered, string part = "") => Clicked(area, out hovered, out _, part);

    /// <summary>
    /// The same, and <paramref name="rightClicked"/> is true on the frame the
    /// right button goes down over <paramref name="area"/>.
    /// </summary>
    public bool Clicked(Rect area, out bool hovered, out bool rightClicked, string part = "")
    {
        if (_interaction.PopupOpen || !Enabled)
        {
            hovered = false;
            rightClicked = false;
            return false;
        }

        return Interact.Clicked(Join(part), area, VisibleArea, out hovered, out rightClicked);
    }

    /// <summary>
    /// True while the left button, pressed over <paramref name="area"/>, is
    /// still held, even when the mouse has moved off it. For sliders.
    /// </summary>
    public bool Held(Rect area, out bool hovered, string part = "")
    {
        if (_interaction.PopupOpen || !Enabled)
        {
            hovered = false;
            return false;
        }

        return Interact.Held(Join(part), area, VisibleArea, out hovered);
    }

    // ── Text ────────────────────────────────────────────────────────────

    /// <summary>
    /// True while this control's popup is open. Only one popup is open at a time.
    /// A row disabled by its <c>EnableIf</c> reports false, so a popup opened before the
    /// row was locked is not drawn (and so closes) and can't be interacted with while it dims.
    /// </summary>
    public bool PopupOpen => Enabled && _interaction.PopupOwner == Id;

    // The popup's shared keyboard/scroll state (one popup is open at a time).
    internal Laniakea.Input.Interaction PopupInput => _interaction;

    internal Laniakea.Input.Interaction Interaction => _interaction;

    internal Rect VisibleArea { get; }

    internal bool PopupOpenedThisFrame => _interaction.PopupOpenedFrame == ImGui.GetFrameCount();

    /// <summary>Opens this control's popup (closing any other). A locked row can't open one.</summary>
    public void OpenPopup()
    {
        if (Enabled) _interaction.OpenPopup(Id, ImGui.GetFrameCount());
    }

    /// <summary>Opens this control's popup, or closes it if it is open (a second click on the field).</summary>
    public void TogglePopup()
    {
        if (PopupOpen) ClosePopup();
        else OpenPopup();
    }

    /// <summary>Closes this control's popup if it is open.</summary>
    public void ClosePopup()
    {
        if (PopupOpen) _interaction.ClosePopup();
    }

    // ── Keys ────────────────────────────────────────────────────────────

    /// <summary>True while this control is capturing keys (see <see cref="StartKeyCapture"/>).</summary>
    public bool CapturingKeys => _interaction.CaptureOwner == Id;

    /// <summary>
    /// Starts capturing keys for this control. While capturing, the menu key
    /// does not hide the menu. Call <see cref="StopKeyCapture"/> when done.
    /// </summary>
    public void StartKeyCapture() => _interaction.StartCapture(Id);

    /// <summary>Stops waiting for a key (started with <see cref="StartKeyCapture"/>).</summary>
    public void StopKeyCapture() => _interaction.StopCapture(Id);

    /// <summary>Call each frame while still capturing, so a capture whose row stops drawing is dropped (not left dangling).</summary>
    internal void KeepKeyCapture() => _interaction.MarkCaptureDrawn();

    /// <summary>True while <paramref name="key"/> is held, anywhere in Windows.</summary>
    public bool IsKeyDown(Key key) => App.IsKeyDown(key);

    /// <summary>The menu and panic keys. They can't be bound to settings.</summary>
    public bool IsReserved(Key key) => _interaction.IsReserved(key);

    // ── Changes ─────────────────────────────────────────────────────────

    /// <summary>
    /// Reports that the setting changed. Only needed when the control edits
    /// an object in place; a new value passed back through <c>ref</c> is
    /// noticed automatically.
    /// </summary>
    public void Changed() => _interaction.NotifyChanged(_row);

    /// <summary>
    /// The same control with smaller <paramref name="bounds"/>, to draw another
    /// control inside part of this one (the Bind row draws a keybind chip and a mode button).
    /// </summary>
    public ControlContext Within(Rect bounds) =>
        new(Painter, Theme, bounds, Id, _interaction, VisibleArea, Key, Enabled, fade: false, row: _row);

    /// <summary>
    /// A context for a part of a composite control, drawn in
    /// <paramref name="bounds"/> with its own <paramref name="id"/>: a child can
    /// open its own popup, capture keys and type, separately from its parent and
    /// from the other children. Use a different <paramref name="id"/> for each part.
    /// </summary>
    public ControlContext Child(Rect bounds, string id) =>
        // Scope the child id under this row's id, so two rows using the same child id (e.g. "mode") don't share state.
        new(Painter, Theme, bounds, Join(id), _interaction, VisibleArea, Key, Enabled, fade: false, row: _row);
}
