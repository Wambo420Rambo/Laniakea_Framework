using System;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace Laniakea.Bridge;

public sealed partial class LaniakeaLink
{
    private static readonly bool Windows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    private NamedPipeClientStream OpenPipe() => Windows
        ? new NamedPipeClientStream(".", _pipe, PipeDirection.InOut, PipeOptions.Asynchronous,
            TokenImpersonationLevel.Anonymous)
        : new NamedPipeClientStream(".", _pipe, PipeDirection.InOut, PipeOptions.Asynchronous);

    // Check the owner on the connected handle, before sending hello or reading
    // any application data. CurrentUserOnly is not available on older .NET
    // Framework/Mono; this uses the same Win32 security descriptor on both.
    private static bool IsOwnServer(NamedPipeClientStream pipe)
    {
        if (!Windows) return true;
        const int kernelObject = 6;
        const int ownerInformation = 1;
        var error = GetSecurityInfo(pipe.SafePipeHandle, kernelObject, ownerInformation, out var owner,
            IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out var descriptor);
        try
        {
            if (error != 0 || owner == IntPtr.Zero) return false;
            return IsCurrentProcessUser(owner);
        }
        finally
        {
            if (descriptor != IntPtr.Zero) LocalFree(descriptor);
        }
    }

    private static bool IsCurrentProcessUser(IntPtr owner)
    {
        const int query = 0x0008;
        const int tokenUser = 1;
        if (!OpenProcessToken(GetCurrentProcess(), query, out var token)) return false;
        using (token)
        {
            GetTokenInformation(token, tokenUser, IntPtr.Zero, 0, out var bytes);
            if (bytes <= 0 || bytes > 1024) return false;
            var buffer = Marshal.AllocHGlobal(bytes);
            try
            {
                return GetTokenInformation(token, tokenUser, buffer, bytes, out _) &&
                    EqualSid(owner, Marshal.ReadIntPtr(buffer));
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("advapi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(IntPtr process, int access, out SafeWaitHandle token);

    [DllImport("advapi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetTokenInformation(SafeWaitHandle token, int information, IntPtr buffer, int length, out int returnedLength);

    [DllImport("advapi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EqualSid(IntPtr first, IntPtr second);

    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern uint GetSecurityInfo(SafePipeHandle handle, int type, int information, out IntPtr owner,
        IntPtr group, IntPtr dacl, IntPtr sacl, out IntPtr descriptor);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern IntPtr LocalFree(IntPtr memory);
}
