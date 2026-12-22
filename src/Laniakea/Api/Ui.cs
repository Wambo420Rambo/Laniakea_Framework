using System.Numerics;
using Laniakea.Input;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// Immediate widgets: describe the screen every frame from your own state, and
/// each widget returns true on the frame the user changes it. Used by code pages
/// (<see cref="PageList.Add"/>). The widgets are the same controls the attributes
/// use, with the same theme, and small functions that draw widgets compose like components.
/// <code>menu.Pages.Add("Playground", ui =>
/// {
///     ui.Toggle("Immortality", ref immortality);
///     if (ui.Button("Reset")) immortality = false;
/// });</code>
/// Widgets are told apart by their label; give two widgets with the same label an <c>id</c>.
/// </summary>
public sealed partial class Ui
{
    private readonly Skin _skin;
    private readonly Interaction _interaction;
    private readonly string _scope;
    private readonly Dictionary<(string Kind, string Key), Widget> _widgets = [];
    private Rect _visible;
    private float _x, _y, _width, _bottom;
    private Rect _last;
    private bool _same;

    private sealed class Widget(string id)
    {
        public string Id { get; } = id;
        public Control? Control;
        public float Height; // a card's height last frame
        public object? State; // a table's sort, a tree node's open flag, a menu's place
        public (double, double, double, string?, string) Shape; // the arguments the control was made with
    }

    // True when the control must be made again: there is none yet, or the call's arguments changed.
    private static bool Reshape(Widget widget, (double, double, double, string?, string) shape)
    {
        if (widget.Control is not null && widget.Shape == shape) return false;
        widget.Shape = shape;
        return true;
    }

    internal Ui(Skin skin, Interaction interaction, string scope)
    {
        _skin = skin;
        _interaction = interaction;
        _scope = scope;
    }

    /// <summary>The theme to draw with.</summary>
    public Theme Theme => _skin.Theme;

    /// <summary>Draws anything, anywhere: rectangles, text, pictures.</summary>
    public Painter Painter { get; private set; }

    /// <summary>The width widgets get at the current place (a column's or a card's, inside its padding).</summary>
    public float Width => _width;

    /// <summary>Where the next widget goes.</summary>
    public Vector2 Cursor => new(_x, _y);

    internal void Begin(Painter painter, Rect area, Rect visible)
    {
        Painter = painter;
        _visible = visible;
        (_x, _y, _width, _bottom) = (area.X, area.Y, area.W, area.Y);
        _last = new Rect(area.X, area.Y, 0f, 0f);
        _same = false;
    }

    /// <summary>The height everything took, from the top of the area.</summary>
    internal float End(Rect area) => MathF.Max(_bottom, _y) - area.Y;

    /// <summary>Puts the next widget to the right of the last one, on the same line.</summary>
    public void Same() => _same = true;

    /// <summary>Empty space before the next widget.</summary>
    public void Spacer(float height = 8f) => _y += height;

    /// <summary>
    /// Reserves the next line, <paramref name="height"/> tall, and returns it to draw in yourself.
    /// After <see cref="Same"/>, the rest of the last line instead.
    /// </summary>
    public Rect Next(float height)
    {
        Rect rect;
        if (_same && _last.W > 0f)
        {
            var x = _last.Right + Theme.RowGap;
            rect = new Rect(x, _last.Y, MathF.Max(0f, _x + _width - x), MathF.Max(height, _last.H));
        }
        else
        {
            rect = new Rect(_x, _y, _width, height);
        }

        _same = false;
        _last = rect;
        _y = MathF.Max(_y, rect.Bottom + Theme.RowGap);
        _bottom = MathF.Max(_bottom, rect.Bottom);
        return rect;
    }

    /// <summary>A line with <paramref name="label"/> on the left; returns the slot on the right for your own drawing.</summary>
    public Rect Row(string label, float height = 0f)
    {
        var row = Next(height > 0f ? height : Theme.RowHeight);
        var slotWidth = MathF.Min(Theme.ControlWidth, row.W * 0.6f);
        var slot = new Rect(row.Right - slotWidth, row.Y, slotWidth, row.H);
        Painter.Text(TextStyle.Body, new Rect(row.X, row.Y, slot.X - row.X - 6f, MathF.Min(row.H, Theme.RowHeight)), label, Theme.Ink);
        return slot;
    }

    /// <summary>Draws <paramref name="left"/> and <paramref name="right"/> side by side, each in half the width.</summary>
    public void Columns(Action<Ui> left, Action<Ui> right)
    {
        var (x, y, width) = (_x, _y, _width);
        var half = (width - Theme.ColumnGap) * 0.5f;
        (_width, _same) = (half, false);
        left(this);
        var leftBottom = _y;
        (_x, _y) = (x + half + Theme.ColumnGap, y);
        right(this);
        (_x, _y, _width) = (x, MathF.Max(leftBottom, _y), width);
    }

    /// <summary>A themed card with <paramref name="title"/> around what <paramref name="body"/> draws.</summary>
    public void Card(string title, Action<Ui> body, string? id = null)
    {
        var widget = Get(id ?? title, "card");
        var t = Theme;
        var card = Next(MathF.Max(widget.Height, 40f));
        Painter.Fill(card, t.Surface, t.CardRadius);
        Painter.Border(card, t.Line, t.CardRadius);
        Painter.Text(TextStyle.Caption, new Rect(card.X + t.CardPaddingX, card.Y + 6f, card.W - t.CardPaddingX * 2f, 22f), title, t.Ink3);

        var (x, width, bottom) = (_x, _width, _bottom);
        (_x, _y, _width, _same) = (card.X + t.CardPaddingX, card.Y + 34f, card.W - t.CardPaddingX * 2f, false);
        _bottom = _y;
        // Clip the body to the card so content that grew this frame (or a fold/unfold) can't spill past the
        // background, which is drawn from last frame's height; next frame the card is the right size.
        Painter.PushClip(card);
        body(this);
        Painter.PopClip();
        widget.Height = MathF.Max(_bottom, _y - t.RowGap) - card.Y + t.CardPaddingBottom + 6f;
        (_x, _width) = (x, width);
        _y = card.Y + widget.Height + t.SectionGap;
        _bottom = MathF.Max(bottom, card.Y + widget.Height);
        _last = card with { H = widget.Height };
    }

    // One widget's state (its control, its ImGui id), made the first time its (kind, id/label) is seen.
    // The kind is part of the key so a toggle and a slider that share a label stay separate.
    private Widget Get(string key, string kind)
    {
        if (_widgets.TryGetValue((kind, key), out var widget)) return widget;
        return _widgets[(kind, key)] = new Widget($"##ui.{_scope}.{kind}.{key}");
    }

    internal Control? ControlOf(string kind, string key) =>
        _widgets.TryGetValue((kind, key), out var widget) ? widget.Control : null;

    internal object? StateOf(string kind, string key) =>
        _widgets.TryGetValue((kind, key), out var widget) ? widget.State : null;

    /// <summary>The last popup's clamped area (for tests).</summary>
    internal Rect LastPopupBounds => _interaction.LastPopupBounds;

    private ControlContext Context(Rect bounds, Widget widget, string label) =>
        new(Painter, Theme, bounds, widget.Id, _interaction, _visible, label);

    /// <summary>Tells the menu settings changed outside a widget (so they are checked and saved).</summary>
    // A callback (a [Button] method) may have edited anything, so the whole menu is checked.
    internal void MarkChanged() => _interaction.NotifyChanged(null);

    // A value widget only wrote a value through its ref, so the menu checks its value slots, not every object's JSON.
    private bool Report(bool changed)
    {
        if (changed) _interaction.NotifyValuesChanged();
        return changed;
    }
}
