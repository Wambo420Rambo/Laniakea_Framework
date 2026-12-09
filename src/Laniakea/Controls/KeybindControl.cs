using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// Click, then press a key or mouse button (reference <c>DrawKeybind</c>).
/// Esc cancels; Backspace while waiting, or a right-click on the chip, clears
/// the key (None). Keys already held when capture starts must be released
/// first, and the click that started capture must be released before a
/// mouse button can be bound. A modifier (Shift, Ctrl, Alt) is only bound if
/// no other key goes down in the same frame. The menu and panic keys can't
/// be bound.
/// </summary>
internal sealed class KeybindControl : Control<Key>
{
    private static readonly Key[] Candidates = Enum.GetValues<Key>().Where(key => key != Key.None).ToArray();

    private readonly HashSet<Key> _heldAtStart = [];
    private readonly HashSet<Key> _down = [];
    private bool _mouseReleased;

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref Key value)
    {
        if (context.CapturingKeys)
        {
            context.KeepKeyCapture();
            Capture(context, ref value);
        }

        var clicked = context.Clicked(context.Bounds, out var hovered, out var rightClicked);
        if (clicked && !context.CapturingKeys)
            Start(context);
        else if (rightClicked && !context.CapturingKeys && value != Key.None)
            value = Key.None;

        var theme = context.Theme;
        var waiting = context.CapturingKeys;
        context.Painter.Fill(context.Bounds, waiting ? Painter.WithAlpha(theme.Accent, 0.45f) : theme.Hover, theme.FrameRadius);
        context.Painter.Border(context.Bounds, waiting ? theme.Accent : hovered ? theme.AccentLine : theme.Line, theme.FrameRadius);
        context.Painter.Text(TextStyle.Body, context.Bounds, waiting ? "press a key." : Keys.Name(value), theme.Ink, Align.Center);
    }

    private void Start(ControlContext context)
    {
        context.StartKeyCapture();
        _mouseReleased = false;
        _heldAtStart.Clear();
        _down.Clear();
        foreach (var key in Candidates.Where(context.IsKeyDown))
        {
            _heldAtStart.Add(key);
            _down.Add(key);
        }
    }

    private void Capture(ControlContext context, ref Key value)
    {
        if (context.IsKeyDown(Key.Escape))
        {
            context.StopKeyCapture();
            return;
        }

        if (context.IsKeyDown(Key.Backspace) && !_heldAtStart.Contains(Key.Backspace))
        {
            value = Key.None;
            context.StopKeyCapture();
            return;
        }

        if (!_mouseReleased && !Candidates.Where(IsMouse).Any(context.IsKeyDown))
            _mouseReleased = true;

        Key? pressed = null;
        Key? modifier = null;
        foreach (var key in Candidates)
        {
            if (!context.IsKeyDown(key))
            {
                _down.Remove(key);
                _heldAtStart.Remove(key);
                continue;
            }

            var isNew = _down.Add(key) && !_heldAtStart.Contains(key);
            var allowed = (_mouseReleased || !IsMouse(key)) && !context.IsReserved(key) && key is not (Key.Escape or Key.Backspace);
            if (!isNew || !allowed) continue;

            if (IsModifier(key)) modifier ??= key;
            else pressed ??= key;
        }

        if ((pressed ?? modifier) is { } chosen)
        {
            value = chosen;
            context.StopKeyCapture();
        }
    }

    private static bool IsMouse(Key key) => key is >= Key.Mouse1 and <= Key.Mouse5;

    private static bool IsModifier(Key key) => key is Key.Shift or Key.Ctrl or Key.Alt
        or Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt;
}
