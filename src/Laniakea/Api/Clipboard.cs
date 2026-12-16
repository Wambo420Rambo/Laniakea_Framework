using System.Runtime.InteropServices;
using ImGuiNET;

namespace Laniakea;

/// <summary>Plain text to and from the Windows clipboard (ImGui's own clipboard elsewhere, for tests). From any thread.</summary>
public static partial class Clipboard
{
    /// <summary>Puts <paramref name="text"/> on the clipboard.</summary>
    public static void SetText(string text) => TrySetText(text);

    /// <summary>Puts text on the clipboard, or returns false if it could not be written.</summary>
    public static bool TrySetText(string text)
    {
        if (!OperatingSystem.IsWindows())
        {
            ImGui.SetClipboardText(text);
            return true;
        }

        // A message-only window provides a real owner without depending on an
        // overlay being open or on the caller running on the overlay thread.
        return WriteWithOwner(
            () => Overlay.Native.CreateWindowExW(0, "STATIC", "", 0, 0, 0, 0, 0, (IntPtr)(-3),
                IntPtr.Zero, IntPtr.Zero, IntPtr.Zero),
            OpenClipboard, () => CloseClipboard(), owner => Overlay.Native.DestroyWindow(owner), () => SetOpenedText(text));
    }

    internal static bool WriteWithOwner(Func<IntPtr> createOwner, Func<IntPtr, bool> open,
        Action close, Action<IntPtr> destroy, Func<bool> write)
    {
        var owner = createOwner();
        if (owner == IntPtr.Zero) return false;
        try
        {
            if (!open(owner)) return false;
            try { return write(); }
            finally { close(); }
        }
        finally { destroy(owner); }
    }

    private static bool SetOpenedText(string text)
    {
        IntPtr memory = IntPtr.Zero;
        try
        {
            memory = GlobalAlloc(GMEM_MOVEABLE, checked((UIntPtr)((text.Length + 1) * 2)));
            if (memory == IntPtr.Zero) return false;
            var target = GlobalLock(memory);
            if (target == IntPtr.Zero) return false;
            try
            {
                Marshal.Copy(text.ToCharArray(), 0, target, text.Length);
                Marshal.WriteInt16(target, text.Length * 2, 0);
            }
            finally { GlobalUnlock(memory); }

            if (!EmptyClipboard() || SetClipboardData(CF_UNICODETEXT, memory) == IntPtr.Zero) return false;
            memory = IntPtr.Zero; // Ownership passed to Windows.
            return true;
        }
        finally
        {
            if (memory != IntPtr.Zero) GlobalFree(memory);
        }
    }

    /// <summary>The clipboard's text, or empty if it holds none.</summary>
    public static unsafe string GetText()
    {
        if (!OperatingSystem.IsWindows()) return ImGui.GetClipboardText() ?? "";
        if (!OpenClipboard(IntPtr.Zero)) return "";
        try
        {
            var data = GetClipboardData(CF_UNICODETEXT);
            if (data == IntPtr.Zero) return "";
            var size = GlobalSize(data);
            if (size < sizeof(char)) return "";
            var source = GlobalLock(data);
            if (source == IntPtr.Zero) return "";
            try
            {
                // GlobalSize can be larger than the text. Read at most the
                // allocation and our text limit, never past either boundary.
                var chars = (int)Math.Min(size / sizeof(char), (nuint)MaxReadCharacters + 1);
                return DecodeText(new ReadOnlySpan<char>((void*)source, chars));
            }
            finally
            {
                GlobalUnlock(data);
            }
        }
        finally
        {
            CloseClipboard();
        }
    }

    private const int MaxReadCharacters = 16 * 1024 * 1024;

    internal static string DecodeText(ReadOnlySpan<char> buffer)
    {
        var end = buffer[..Math.Min(buffer.Length, MaxReadCharacters + 1)].IndexOf('\0');
        return end < 0 ? "" : new string(buffer[..end]);
    }

    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE = 0x0002;

    [LibraryImport("user32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static partial bool OpenClipboard(IntPtr owner);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseClipboard();
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool EmptyClipboard();
    [LibraryImport("user32.dll")] private static partial IntPtr GetClipboardData(uint format);
    [LibraryImport("user32.dll")] private static partial IntPtr SetClipboardData(uint format, IntPtr memory);
    [LibraryImport("kernel32.dll")] private static partial IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
    [LibraryImport("kernel32.dll")] private static partial nuint GlobalSize(IntPtr memory);
    [LibraryImport("kernel32.dll")] private static partial IntPtr GlobalLock(IntPtr memory);
    [LibraryImport("kernel32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool GlobalUnlock(IntPtr memory);
    [LibraryImport("kernel32.dll")] private static partial IntPtr GlobalFree(IntPtr memory);
}
