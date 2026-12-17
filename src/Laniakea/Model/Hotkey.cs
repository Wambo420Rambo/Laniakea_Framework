namespace Laniakea.Model;

/// <summary>
/// The key on a <c>[Toggle(Hotkey = ...)]</c> or <c>[Button(Hotkey = ...)]</c> row.
/// The user can rebind it from the chip in the row; it is saved beside the
/// row's value as <c>"Name.hotkey"</c>, in the settings file and in configs.
/// </summary>
internal sealed class Hotkey(Key defaultKey)
{
    private bool _wasDown;
    private Key _watched = defaultKey;

    private Key _menu, _panic;
    public void Reserve(Key menu, Key panic) => (_menu, _panic) = (menu, panic);
    public bool Accepts(Key key) => key == Key.None || key != _menu && key != _panic;

    public Key Default { get; } = defaultKey;

    public volatile Key Key = defaultKey;

    /// <summary>The chip drawn in the row (keeps its own capture state).</summary>
    public KeybindControl Chip { get; } = new();

    /// <summary>True once per press of <see cref="Key"/> (<paramref name="down"/> is its state). Call every frame; a paused frame only remembers the state.</summary>
    public bool Pressed(bool down, bool paused)
    {
        // A key just bound is usually still held from binding it: wait for its next press.
        var key = Key;
        var pressed = key == _watched && down && !_wasDown && !paused && key != Key.None;
        _watched = key;
        _wasDown = down;
        return pressed;
    }

    /// <summary>The settings file key for <paramref name="memberName"/>'s hotkey.</summary>
    public static string JsonName(string memberName) => memberName + ".hotkey";
}
