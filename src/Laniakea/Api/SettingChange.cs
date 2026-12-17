namespace Laniakea;

/// <summary>Where a change to a setting came from.</summary>
public enum ChangeReason
{
    /// <summary>The user edited a row in the menu or pressed a row's hotkey.</summary>
    User,

    /// <summary>Your code changed it with <see cref="LaniakeaApp{TSettings}.Set"/>.</summary>
    Code,

    /// <summary>The settings file was read at start-up.</summary>
    Load,

    /// <summary>The user pressed Reset, or right-clicked a row to set it back to its default.</summary>
    Reset,

    /// <summary>The user loaded or imported a config.</summary>
    Config,

    /// <summary>The user pressed Ctrl+Z in the menu.</summary>
    Undo,

    /// <summary>The game changed it through the bridge (<c>link.Set</c>, see <see cref="LaniakeaBridge.AllowGameChanges"/>).</summary>
    Game,

    /// <summary>The user pressed Ctrl+Y (or Ctrl+Shift+Z) in the menu and got back what Ctrl+Z took back.</summary>
    Redo,
}

/// <summary>
/// One setting that changed. <see cref="Name"/> is the member's name in your
/// settings class. <see cref="OldValue"/> is a copy of the value before the
/// change; <see cref="NewValue"/> is the value now in your settings object.
/// </summary>
public sealed class SettingChange(string name, object? oldValue, object? newValue, ChangeReason reason)
{
    /// <summary>The member's name in your settings class (a hotkey rebind is <c>Member.hotkey</c>).</summary>
    public string Name { get; init; } = name;

    /// <summary>A copy of the value before the change, or null if its custom codec couldn't reconstruct it.</summary>
    public object? OldValue { get; init; } = oldValue;

    /// <summary>The value now in your settings object.</summary>
    public object? NewValue { get; init; } = newValue;

    /// <summary>Where the change came from.</summary>
    public ChangeReason Reason { get; init; } = reason;

    // The row it came from, for the bridge's shared-row filter.
    internal Model.Row? Row { get; init; }
    internal Model.Row? HotkeyRow { get; init; }
    internal Model.ControlSnapshot? OldSnapshot { get; init; }
    internal Model.ListMembership? OldMembership { get; init; }

    /// <summary>"Name: old -> new (Reason)", for logs.</summary>
    public override string ToString() => $"{Name}: {OldValue} -> {NewValue} ({Reason})";
}
