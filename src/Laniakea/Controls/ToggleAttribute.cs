using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>On/off switch for a <c>bool</c>.</summary>
public sealed class ToggleAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <summary>
    /// A key that flips the toggle from anywhere, menu open or not, with a
    /// notice ("Immortality on"). The row shows the key; the user can rebind it.
    /// </summary>
    public Key Hotkey { get; set; }

    // ToggleControl edits a bool, so Laniakea UI rejects [Toggle] on any other type by itself.
    /// <inheritdoc/>
    public override Control CreateControl(Type valueType) => new ToggleControl();
}
