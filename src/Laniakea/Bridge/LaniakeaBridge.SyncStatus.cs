using Laniakea.Bridge;

namespace Laniakea;

public sealed partial class LaniakeaBridge
{
    internal void SettingSkipped(string name)
    {
        MarkIncomplete();
        if (WarnOnce("format:" + name))
            _hooks.Log.Warn($"Bridge \"{Name}\": the setting \"{name}\" could not be read or formatted within the bridge's size limits, so the game doesn't get it.");
    }

    internal void MarkIncomplete()
    {
        if (_incomplete || _session is not { } session || !_server.IsCurrent(session)) return;
        _incomplete = true;
        _partialPending = Send(session, Wire.Partial) == BridgeServer.SendResult.Full;
        _hooks.Log.Warn("Bridge sync incomplete. Check saved types and size limits, then reconnect.");
    }
}
