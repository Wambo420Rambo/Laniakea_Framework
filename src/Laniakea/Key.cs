namespace Laniakea;

/// <summary>
/// A keyboard key or mouse button. Each value is its Windows virtual-key code,
/// so Laniakea UI can poll it directly.
/// </summary>
public enum Key
{
    /// <summary>None.</summary>
    None = 0x00,

    /// <summary>Mouse button 1.</summary>
    Mouse1 = 0x01, // left
    /// <summary>Mouse button 2.</summary>
    Mouse2 = 0x02, // right
    /// <summary>Mouse button 3.</summary>
    Mouse3 = 0x04, // middle
    /// <summary>Mouse button 4.</summary>
    Mouse4 = 0x05, // back
    /// <summary>Mouse button 5.</summary>
    Mouse5 = 0x06, // forward

    /// <summary>Backspace.</summary>
    Backspace = 0x08,
    /// <summary>Tab.</summary>
    Tab = 0x09,
    /// <summary>Enter.</summary>
    Enter = 0x0D,
    /// <summary>Shift.</summary>
    Shift = 0x10,
    /// <summary>Ctrl.</summary>
    Ctrl = 0x11,
    /// <summary>Alt.</summary>
    Alt = 0x12,
    /// <summary>Pause.</summary>
    Pause = 0x13,
    /// <summary>Caps lock.</summary>
    CapsLock = 0x14,
    /// <summary>Escape.</summary>
    Escape = 0x1B,
    /// <summary>Space.</summary>
    Space = 0x20,
    /// <summary>Page up.</summary>
    PageUp = 0x21,
    /// <summary>Page down.</summary>
    PageDown = 0x22,
    /// <summary>End.</summary>
    End = 0x23,
    /// <summary>Home.</summary>
    Home = 0x24,
    /// <summary>Left.</summary>
    Left = 0x25,
    /// <summary>Up.</summary>
    Up = 0x26,
    /// <summary>Right.</summary>
    Right = 0x27,
    /// <summary>Down.</summary>
    Down = 0x28,
    /// <summary>Print screen.</summary>
    PrintScreen = 0x2C,
    /// <summary>Insert.</summary>
    Insert = 0x2D,
    /// <summary>Delete.</summary>
    Delete = 0x2E,

    /// <summary>The 0 key above the letters.</summary>
    D0 = 0x30,
    /// <summary>The 1 key above the letters.</summary>
    D1,
    /// <summary>The 2 key above the letters.</summary>
    D2,
    /// <summary>The 3 key above the letters.</summary>
    D3,
    /// <summary>The 4 key above the letters.</summary>
    D4,
    /// <summary>The 5 key above the letters.</summary>
    D5,
    /// <summary>The 6 key above the letters.</summary>
    D6,
    /// <summary>The 7 key above the letters.</summary>
    D7,
    /// <summary>The 8 key above the letters.</summary>
    D8,
    /// <summary>The 9 key above the letters.</summary>
    D9,

    /// <summary>The A key.</summary>
    A = 0x41,
    /// <summary>The B key.</summary>
    B,
    /// <summary>The C key.</summary>
    C,
    /// <summary>The D key.</summary>
    D,
    /// <summary>The E key.</summary>
    E,
    /// <summary>The F key.</summary>
    F,
    /// <summary>The G key.</summary>
    G,
    /// <summary>The H key.</summary>
    H,
    /// <summary>The I key.</summary>
    I,
    /// <summary>The J key.</summary>
    J,
    /// <summary>The K key.</summary>
    K,
    /// <summary>The L key.</summary>
    L,
    /// <summary>The M key.</summary>
    M,
    /// <summary>The N key.</summary>
    N,
    /// <summary>The O key.</summary>
    O,
    /// <summary>The P key.</summary>
    P,
    /// <summary>The Q key.</summary>
    Q,
    /// <summary>The R key.</summary>
    R,
    /// <summary>The S key.</summary>
    S,
    /// <summary>The T key.</summary>
    T,
    /// <summary>The U key.</summary>
    U,
    /// <summary>The V key.</summary>
    V,
    /// <summary>The W key.</summary>
    W,
    /// <summary>The X key.</summary>
    X,
    /// <summary>The Y key.</summary>
    Y,
    /// <summary>The Z key.</summary>
    Z,

    /// <summary>Numpad 0.</summary>
    NumPad0 = 0x60,
    /// <summary>Numpad 1.</summary>
    NumPad1,
    /// <summary>Numpad 2.</summary>
    NumPad2,
    /// <summary>Numpad 3.</summary>
    NumPad3,
    /// <summary>Numpad 4.</summary>
    NumPad4,
    /// <summary>Numpad 5.</summary>
    NumPad5,
    /// <summary>Numpad 6.</summary>
    NumPad6,
    /// <summary>Numpad 7.</summary>
    NumPad7,
    /// <summary>Numpad 8.</summary>
    NumPad8,
    /// <summary>Numpad 9.</summary>
    NumPad9,
    /// <summary>Num pad multiply.</summary>
    NumPadMultiply = 0x6A,
    /// <summary>Num pad add.</summary>
    NumPadAdd = 0x6B,
    /// <summary>Num pad subtract.</summary>
    NumPadSubtract = 0x6D,
    /// <summary>Num pad decimal.</summary>
    NumPadDecimal = 0x6E,
    /// <summary>Num pad divide.</summary>
    NumPadDivide = 0x6F,

    /// <summary>The F1 key.</summary>
    F1 = 0x70,
    /// <summary>The F2 key.</summary>
    F2,
    /// <summary>The F3 key.</summary>
    F3,
    /// <summary>The F4 key.</summary>
    F4,
    /// <summary>The F5 key.</summary>
    F5,
    /// <summary>The F6 key.</summary>
    F6,
    /// <summary>The F7 key.</summary>
    F7,
    /// <summary>The F8 key.</summary>
    F8,
    /// <summary>The F9 key.</summary>
    F9,
    /// <summary>The F10 key.</summary>
    F10,
    /// <summary>The F11 key.</summary>
    F11,
    /// <summary>The F12 key.</summary>
    F12,
    /// <summary>The F13 key.</summary>
    F13,
    /// <summary>The F14 key.</summary>
    F14,
    /// <summary>The F15 key.</summary>
    F15,
    /// <summary>The F16 key.</summary>
    F16,
    /// <summary>The F17 key.</summary>
    F17,
    /// <summary>The F18 key.</summary>
    F18,
    /// <summary>The F19 key.</summary>
    F19,
    /// <summary>The F20 key.</summary>
    F20,
    /// <summary>The F21 key.</summary>
    F21,
    /// <summary>The F22 key.</summary>
    F22,
    /// <summary>The F23 key.</summary>
    F23,
    /// <summary>The F24 key.</summary>
    F24,

    /// <summary>Num lock.</summary>
    NumLock = 0x90,
    /// <summary>Scroll lock.</summary>
    ScrollLock = 0x91,
    /// <summary>Left shift.</summary>
    LeftShift = 0xA0,
    /// <summary>Right shift.</summary>
    RightShift = 0xA1,
    /// <summary>Left ctrl.</summary>
    LeftCtrl = 0xA2,
    /// <summary>Right ctrl.</summary>
    RightCtrl = 0xA3,
    /// <summary>Left alt.</summary>
    LeftAlt = 0xA4,
    /// <summary>Right alt.</summary>
    RightAlt = 0xA5,

    /// <summary>Semicolon.</summary>
    Semicolon = 0xBA,
    /// <summary>Plus.</summary>
    Plus = 0xBB, // the "= +" key
    /// <summary>Comma.</summary>
    Comma = 0xBC,
    /// <summary>Minus.</summary>
    Minus = 0xBD,
    /// <summary>Period.</summary>
    Period = 0xBE,
    /// <summary>Slash.</summary>
    Slash = 0xBF,
    /// <summary>Backtick.</summary>
    Backtick = 0xC0,
    /// <summary>Left bracket.</summary>
    LeftBracket = 0xDB,
    /// <summary>Backslash.</summary>
    Backslash = 0xDC,
    /// <summary>Right bracket.</summary>
    RightBracket = 0xDD,
    /// <summary>Quote.</summary>
    Quote = 0xDE,
}
