using System.Runtime.InteropServices;

namespace Laniakea.Input;

/// <summary>Global key state, from anywhere in Windows, focused or not.</summary>
internal static partial class Keyboard
{
    // Off Windows (the tests) no key is ever down.
    // 0x8000: held now. 0x0001: pressed since the last look, so a tap that went down and up
    // between two frames still counts as down once instead of being missed.
    public static bool IsDown(Key key) =>
        key != Key.None && OperatingSystem.IsWindows() && (GetAsyncKeyState((int)key) & 0x8001) != 0;

    /// <summary>
    /// Forgets the "pressed since the last look" of every key: called before keys count
    /// again (start, the game back in front), so an old press doesn't fire a hotkey.
    /// </summary>
    public static void ForgetTaps()
    {
        if (!OperatingSystem.IsWindows()) return;
        for (var key = 1; key < 255; key++) GetAsyncKeyState(key);
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int virtualKey);
}
