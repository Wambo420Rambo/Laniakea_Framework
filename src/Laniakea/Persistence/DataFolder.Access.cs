using System.Runtime.InteropServices;

namespace Laniakea.Persistence;

// Building an app (Create) must not write: Locate asks Windows whether this user may
// create files in a folder instead of creating a probe file there. Starting the app
// (SettleFiles, Resolve) still makes the real write test.
internal static partial class DataFolder
{
    /// <summary>
    /// True when the folder's permissions let this process create files in it. Writes
    /// nothing. When the answer can't be worked out, true: the exe folder, as before
    /// there was a per-user folder, and start-up's write test decides for real.
    /// </summary>
    internal static bool MayCreateFiles(string folder)
    {
        if (!OperatingSystem.IsWindows()) return true;
        try
        {
            if (!Directory.Exists(folder)) return false;
            return AccessCheckAddFile(Path.GetFullPath(folder)) ?? true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return true;
        }
    }

    private static bool? AccessCheckAddFile(string folder)
    {
        const uint ownerGroupDacl = 0x1 | 0x2 | 0x4;
        if (GetNamedSecurityInfoW(folder, FileObject, ownerGroupDacl, out _, out _, out _, out _, out var descriptor) != 0)
            return null;
        var process = IntPtr.Zero;
        var impersonation = IntPtr.Zero;
        try
        {
            if (!OpenProcessToken(GetCurrentProcess(), TokenQuery | TokenDuplicate, out process)) return null;
            if (!DuplicateToken(process, SecurityImpersonation, out impersonation)) return null;
            var mapping = new GenericMapping
            {
                Read = 0x120089, // FILE_GENERIC_READ
                Write = 0x120116, // FILE_GENERIC_WRITE
                Execute = 0x1200A0, // FILE_GENERIC_EXECUTE
                All = 0x1F01FF, // FILE_ALL_ACCESS
            };
            var privileges = new byte[256];
            var length = (uint)privileges.Length;
            if (!AccessCheck(descriptor, impersonation, FileAddFile, ref mapping, privileges, ref length, out _, out var allowed))
                return null;
            return allowed;
        }
        finally
        {
            if (impersonation != IntPtr.Zero) CloseHandle(impersonation);
            if (process != IntPtr.Zero) CloseHandle(process);
            LocalFree(descriptor);
        }
    }

    private const int FileObject = 1; // SE_FILE_OBJECT
    private const uint FileAddFile = 0x2; // FILE_ADD_FILE: create a file in a directory
    private const uint TokenQuery = 0x0008;
    private const uint TokenDuplicate = 0x0002;
    private const int SecurityImpersonation = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct GenericMapping
    {
        public uint Read;
        public uint Write;
        public uint Execute;
        public uint All;
    }

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint GetNamedSecurityInfoW(string name, int type, uint information,
        out IntPtr owner, out IntPtr group, out IntPtr dacl, out IntPtr sacl, out IntPtr descriptor);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DuplicateToken(IntPtr token, int level, out IntPtr duplicate);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AccessCheck(IntPtr descriptor, IntPtr token, uint desired, ref GenericMapping mapping,
        [Out] byte[] privileges, ref uint privilegesLength, out uint granted, [MarshalAs(UnmanagedType.Bool)] out bool status);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GetCurrentProcess();

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr handle);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr LocalFree(IntPtr memory);
}
