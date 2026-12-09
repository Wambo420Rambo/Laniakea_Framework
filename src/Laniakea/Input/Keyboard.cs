using System.Runtime.InteropServices;

namespace Laniakea.Input;

/// <summary>Global key state, from anywhere in Windows, focused or not.</summary>
internal static partial class Keyboard
{
    // Off Windows (the tests) no key is ever down.
    public static bool IsDown(Key key) =>
        key != Key.None && OperatingSystem.IsWindows() && (GetAsyncKeyState((int)key) & 0x8000) != 0;

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int virtualKey);
}
