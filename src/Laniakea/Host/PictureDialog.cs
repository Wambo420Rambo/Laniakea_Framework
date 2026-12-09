using System.Runtime.InteropServices;

namespace Laniakea.Host;

/// <summary>
/// The Windows "Open" dialog for picking a picture. It runs on its own
/// thread so the overlay keeps drawing; the menu hides while it is open
/// (the overlay is always on top and would cover it otherwise).
/// </summary>
internal static partial class PictureDialog
{
    /// <summary>One app's dialog state (kept in its <see cref="LaniakeaContext"/>).</summary>
    internal sealed class State
    {
        public readonly object Gate = new();
        public string? Owner;
        public bool Done;
        public string? Picked;
    }

    private static State S => LaniakeaContext.Current.Dialog;

    /// <summary>True while the dialog is on screen.</summary>
    public static bool IsOpen
    {
        get
        {
            var s = S;
            lock (s.Gate) return s.Owner is not null && !s.Done;
        }
    }

    /// <summary>
    /// Opens the dialog for the control <paramref name="owner"/>. Does nothing
    /// while it is already open. A result nobody collected is dropped.
    /// </summary>
    public static void Open(string owner)
    {
        var s = S;
        var Gate = s.Gate;
        lock (Gate)
        {
            if (s.Owner is not null && !s.Done) return;
            s.Owner = owner;
            s.Done = false;
            s.Picked = null;
        }

        var thread = new Thread(() =>
        {
            var picked = Show();
            lock (Gate)
            {
                s.Picked = picked;
                s.Done = true;
            }
        })
        {
            IsBackground = true,
            Name = "picture dialog",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    /// <summary>
    /// True once, after the dialog for <paramref name="owner"/> closed.
    /// <paramref name="path"/> is the picked file, or null if it was cancelled.
    /// </summary>
    public static bool TryTake(string owner, out string? path)
    {
        var s = S;
        lock (s.Gate)
        {
            path = null;
            if (s.Owner != owner || !s.Done) return false;
            path = s.Picked;
            s.Owner = null;
            return true;
        }
    }

    private static string? Show()
    {
        const int MaxPath = 1024;
        var buffer = Marshal.AllocHGlobal(MaxPath * sizeof(char));
        var filter = Marshal.StringToHGlobalUni("Pictures (png, jpg, bmp, gif)\0*.png;*.jpg;*.jpeg;*.bmp;*.gif\0All files\0*.*\0\0");
        var title = Marshal.StringToHGlobalUni("Choose a profile picture");
        try
        {
            Marshal.WriteInt16(buffer, 0);
            var dialog = new OpenFileName
            {
                StructSize = Marshal.SizeOf<OpenFileName>(),
                Filter = filter,
                File = buffer,
                MaxFile = MaxPath,
                Title = title,
                Flags = OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR,
            };
            return GetOpenFileNameW(ref dialog) ? Marshal.PtrToStringUni(buffer) : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
            Marshal.FreeHGlobal(filter);
            Marshal.FreeHGlobal(title);
        }
    }

    private const int OFN_PATHMUSTEXIST = 0x00000800;
    private const int OFN_FILEMUSTEXIST = 0x00001000;
    private const int OFN_EXPLORER = 0x00080000;
    private const int OFN_NOCHANGEDIR = 0x00000008;

    [StructLayout(LayoutKind.Sequential)]
    private struct OpenFileName
    {
        public int StructSize;
        public IntPtr Owner;
        public IntPtr Instance;
        public IntPtr Filter; // UTF-16 or 0
        public IntPtr CustomFilter;
        public int MaxCustomFilter;
        public int FilterIndex;
        public IntPtr File;
        public int MaxFile;
        public IntPtr FileTitle;
        public int MaxFileTitle;
        public IntPtr InitialDir; // UTF-16 or 0
        public IntPtr Title; // UTF-16 or 0
        public int Flags;
        public short FileOffset;
        public short FileExtension;
        public IntPtr DefExt; // UTF-16 or 0
        public IntPtr CustData;
        public IntPtr Hook;
        public IntPtr TemplateName; // UTF-16 or 0
        public IntPtr Reserved;
        public int ReservedInt;
        public int FlagsEx;
    }

    [LibraryImport("comdlg32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetOpenFileNameW(ref OpenFileName dialog);
}
