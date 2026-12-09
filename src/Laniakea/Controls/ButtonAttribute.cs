using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// A button that calls a public method with no parameters. Without a
/// <see cref="ControlAttribute.Label"/> the button fills the row; with one,
/// the label is on the left and the button on the right.
/// <code>
/// [Button("Copy config")] public void CopyConfig() { ... }
/// [Button("Reload", Label = "Sounds")] public void ReloadSounds() { ... }
/// </code>
/// The method runs on the menu's render thread, so keep it short and hand
/// longer work to your own thread. If it throws, the menu shows the message
/// as a notification and keeps running.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class ButtonAttribute(string text = "", [CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <summary>Text on the button. Defaults to the method name in words.</summary>
    public string Text { get; } = text;

    /// <summary>Asks "Click again" before running (for things that can't be undone).</summary>
    public bool Confirm { get; set; }

    /// <summary>Its look; <see cref="ButtonStyle.Auto"/> is accent when it fills the row, plain beside a label.</summary>
    public ButtonStyle Style { get; set; }

    /// <summary>A key that presses the button from anywhere, menu open or not. The row shows the key; the user can rebind it.</summary>
    public Key Hotkey { get; set; }

    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        if (Confirm && Hotkey != Key.None)
            throw new NotSupportedException("can't have both Confirm and a Hotkey (a key press can't ask \"Click again\")");
        return new ButtonControl(Text, Label is not null, Confirm, Style);
    }
}
