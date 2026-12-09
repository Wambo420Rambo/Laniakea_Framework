using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Laniakea.Bridge;

// Who may connect: only programs of this Windows user on this machine, and the pipe can't be taken over.
internal sealed partial class BridgeServer
{
    /// <summary>
    /// The pipe for the next game. On Windows its access list allows only this
    /// Windows user and refuses every network logon, and it must be the first
    /// instance of its name: a program that already holds the name (to pose as
    /// the menu) makes this fail instead of sharing it.
    /// </summary>
    private NamedPipeServerStream CreatePipe()
    {
        if (!OperatingSystem.IsWindows())
            return new NamedPipeServerStream(_pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

        var security = new PipeSecurity();
        using var me = WindowsIdentity.GetCurrent();
        security.SetOwner(me.User!);
        security.AddAccessRule(new PipeAccessRule(me.User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
            PipeAccessRights.FullControl, AccessControlType.Deny));
        return NamedPipeServerStreamAcl.Create(_pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance, 0, 0, security);
    }

    /// <summary>The connected game's real process id (Windows), or 0 when it can't be asked.</summary>
    private static int ClientProcess(NamedPipeServerStream server)
    {
        if (!OperatingSystem.IsWindows()) return 0;
        try
        {
            return GetNamedPipeClientProcessId(server.SafePipeHandle.DangerousGetHandle(), out var id) ? (int)id : 0;
        }
        catch (Exception error) when (error is ObjectDisposedException or InvalidOperationException)
        {
            return 0;
        }
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetNamedPipeClientProcessId(IntPtr pipe, out uint processId);
}
