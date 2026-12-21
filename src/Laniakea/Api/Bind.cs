using System.Text.Json.Serialization;

namespace Laniakea;

/// <summary>How a <see cref="Bind"/> decides whether it is active.</summary>
public enum BindMode
{
    /// <summary>Active while the key is held down.</summary>
    Hold,

    /// <summary>Each press switches it on or off.</summary>
    Toggle,

    /// <summary>Always active; the key does nothing.</summary>
    Always,

    /// <summary>Never active.</summary>
    Off,
}

/// <summary>
/// A key with a mode. Put <c>[Keybind]</c> on a <c>Bind</c> field and the row
/// shows the key and a mode button (Hold, Toggle, Always, Off); read
/// <see cref="IsActive"/> from any thread.
/// <code>[Keybind] public Bind AimKey = new(Key.Mouse5, BindMode.Hold);
/// ...
/// if (settings.AimKey.IsActive) { ... }</code>
/// </summary>
/// <remarks>
/// Toggle presses are counted by the menu each frame, so a Toggle bind only
/// works while it is a row in the running menu. No bind is active while the
/// user types in a text box or sets a keybind, so typing "e" in a name
/// doesn't fire it. With a <c>Target</c> and <c>KeysOnlyWhenTargetFocused</c>
/// (the default), Hold and Toggle binds only react while the game or the
/// menu is in front, so a held key in another app does nothing; an Always
/// bind stays on. Read it through your settings object each time: Load,
/// Reset and configs put a new <c>Bind</c> in the field.
/// </remarks>
public sealed class Bind
{
    private volatile bool _toggled;
    private bool _wasDown;

    /// <summary>A bind with no key (None), held mode.</summary>
    public Bind() { }

    /// <summary>A bind on <paramref name="key"/> that works as <paramref name="mode"/> says.</summary>
    public Bind(Key key, BindMode mode = BindMode.Hold)
    {
        Key = key;
        Mode = mode;
    }

    /// <summary>The key or mouse button. None turns the bind off.</summary>
    public Key Key { get; set; }

    /// <summary>How the key works: hold, toggle, always on or off.</summary>
    public BindMode Mode { get; set; }

    /// <summary>True when the bind is on right now. Safe from any thread.</summary>
    [JsonIgnore]
    public bool IsActive => Mode switch
    {
        BindMode.Always => true,
        BindMode.Hold => !Paused && Owner?.KeysAllowed != false && Usable && (Owner is { } owner ? owner.IsKeyDown(Key) : Keys.IsDown(Key)),
        BindMode.Toggle => _toggled && !Paused && Usable,
        _ => false,
    };

    /// <summary>The app whose menu ticks this bind; it says when binds are paused (the user types or sets a key).</summary>
    internal volatile Host.LaniakeaContext? Owner;

    private bool Paused => Owner?.BindsPaused == true;

    // No key, or the menu or panic key (which a file or config code can still bring), does nothing.
    private bool Usable => Key != Key.None && Owner?.IsReserved(Key) != true;

    /// <summary>Called by the menu once per frame with the key's state.</summary>
    internal void Tick(bool down)
    {
        if (Mode == BindMode.Toggle && down && !_wasDown && !Paused && Usable) _toggled = !_toggled;
        if (Mode != BindMode.Toggle || !Usable) _toggled = false;
        _wasDown = down;
    }

    /// <inheritdoc/>
    public override string ToString() => $"{Key} ({Mode})";
}
