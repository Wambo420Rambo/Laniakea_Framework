using System.Runtime.InteropServices;
using ImGuiNET;

namespace Laniakea;

/// <summary>Plain text to and from the Windows clipboard (ImGui's own clipboard elsewhere, for tests). From any thread.</summary>
public static partial class Clipboard
{
    /// <summary>Puts <paramref name="text"/> on the clipboard.</summary>
    public static void SetText(string text)
    {
        if (!OperatingSystem.IsWindows())
        {
            ImGui.SetClipboardText(text);
            return;
        }

        if (!OpenClipboard(IntPtr.Zero)) return;
        try
        {
            EmptyClipboard();
            var bytes = (text.Length + 1) * 2;
            var memory = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)bytes);
            if (memory == IntPtr.Zero) return;
            var target = GlobalLock(memory);
            Marshal.Copy(text.ToCharArray(), 0, target, text.Length);
            Marshal.WriteInt16(target, text.Length * 2, 0);
            GlobalUnlock(memory);
            if (SetClipboardData(CF_UNICODETEXT, memory) == IntPtr.Zero)
                GlobalFree(memory);
        }
        finally
        {
            CloseClipboard();
        }
    }

    /// <summary>The clipboard's text, or empty if it holds none.</summary>
    public static string GetText()
    {
        if (!OperatingSystem.IsWindows()) return ImGui.GetClipboardText() ?? "";
        if (!OpenClipboard(IntPtr.Zero)) return "";
        try
        {
            var data = GetClipboardData(CF_UNICODETEXT);
            if (data == IntPtr.Zero) return "";
            var source = GlobalLock(data);
            try
            {
                return Marshal.PtrToStringUni(source) ?? "";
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

    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE = 0x0002;

    [LibraryImport("user32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static partial bool OpenClipboard(IntPtr owner);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseClipboard();
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool EmptyClipboard();
    [LibraryImport("user32.dll")] private static partial IntPtr GetClipboardData(uint format);
    [LibraryImport("user32.dll")] private static partial IntPtr SetClipboardData(uint format, IntPtr memory);
    [LibraryImport("kernel32.dll")] private static partial IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
    [LibraryImport("kernel32.dll")] private static partial IntPtr GlobalLock(IntPtr memory);
    [LibraryImport("kernel32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool GlobalUnlock(IntPtr memory);
    [LibraryImport("kernel32.dll")] private static partial IntPtr GlobalFree(IntPtr memory);
}
