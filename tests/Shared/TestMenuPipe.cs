using System;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Laniakea.Tests.Shared;

internal static class TestMenuPipe
{
    // Synthetic menus must use the same account ownership as the real menu.
    // The Windows default owner (also used by CurrentUserOnly) can be the
    // Administrators group on an elevated runner, not the current user's SID.
    internal static NamedPipeServerStream Open(string pipeName)
    {
#if NETFRAMEWORK
        if (Environment.OSVersion.Platform != PlatformID.Win32NT)
            return new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
#else
        if (!OperatingSystem.IsWindows())
            return new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
#endif
        using var me = WindowsIdentity.GetCurrent();
        var user = me.User ?? throw new InvalidOperationException("The test runner has no Windows account SID.");
        var security = new PipeSecurity();
        security.SetOwner(user);
        security.AddAccessRule(new PipeAccessRule(user, PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
            PipeAccessRights.FullControl, AccessControlType.Deny));
#if NETFRAMEWORK
        return new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous, 0, 0, security);
#else
        return NamedPipeServerStreamAcl.Create(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous, 0, 0, security);
#endif
    }
}
