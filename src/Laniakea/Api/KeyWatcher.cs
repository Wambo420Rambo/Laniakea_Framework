using Laniakea.Input;

namespace Laniakea;

/// <summary>
/// Reports the moment a key goes down: call <see cref="Pressed"/> once per
/// tick of your own loop. A key already held when the watcher
/// is created does not count.
/// </summary>
public sealed class KeyWatcher(Key key)
{
    private bool _wasDown = Keyboard.IsDown(key);

    /// <summary>Call once per frame. True only on the frame the key goes down.</summary>
    public bool Pressed() => Pressed(Keyboard.IsDown(key));

    internal bool Pressed(bool down)
    {
        var pressed = down && !_wasDown;
        _wasDown = down;
        return pressed;
    }
}
