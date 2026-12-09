using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// A <see cref="Bind"/>: click, then press a key or mouse button; the mode
/// button beside it picks Hold, Toggle, Always or Off. Read
/// <see cref="Bind.IsActive"/> from any thread.
/// <code>[Keybind] public Bind AimKey = new(Key.Mouse5, BindMode.Hold);</code>
/// For a key that flips a toggle or presses a button, use
/// <c>[Toggle(Hotkey = Key.F1)]</c> or <c>[Button(Hotkey = Key.F5)]</c> instead.
/// </summary>
public sealed class KeybindAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        if (valueType == typeof(Key))
            throw new NotSupportedException(
                "needs a Bind, not a plain Key (a Bind has a mode and pauses while the user types): " +
                "public Bind Name = new(Key.X, BindMode.Hold)");
        RequireType(valueType, typeof(Bind));
        return new BindControl();
    }
}
