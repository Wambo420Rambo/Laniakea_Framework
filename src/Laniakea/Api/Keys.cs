using Laniakea.Input;

namespace Laniakea;

/// <summary>Key and mouse button state, from anywhere in Windows, focused or not. Safe from any thread.</summary>
public static class Keys
{
    /// <summary>True while <paramref name="key"/> is held down.</summary>
    public static bool IsDown(Key key) => Keyboard.IsDown(key);

    /// <summary>The key's name as the menu shows it ("Mouse 4", "Left Shift", "None"). Cached: no allocation.</summary>
    public static string Name(Key key) => Model.KeyNames.Display(key);
}
