using Laniakea.Bridge;
using Laniakea.Host;

namespace Laniakea;

// Menu-thread routing for actions explicitly destined for the game.
public sealed partial class LaniakeaBridge
{
    /// <summary>How often an idle menu says "beat" to a game of protocol 4 or newer (the test seam).</summary>
    internal TimeSpan BeatInterval
    {
        get => _server.BeatInterval;
        set => _server.BeatInterval = value;
    }

    internal bool Pressed(string name)
    {
        if (_session is not { } session || !_server.IsCurrent(session)) return false;
        if (_readyPending)
        {
            Interlocked.Increment(ref _lostPresses);
            Interlocked.Increment(ref _totalLost);
            if (WarnOnce("startup:press"))
                _hooks.Log.Warn($"Bridge \"{Name}\": an action was dropped while the game was still synchronizing settings.");
            return true; // Remote action: do not fall back to running the local button method.
        }

        switch (Send(session, Wire.Line(Wire.Press, name)))
        {
            case BridgeServer.SendResult.Full:
                Interlocked.Increment(ref _lostPresses);
                Interlocked.Increment(ref _totalLost);
                break;
            case BridgeServer.SendResult.TooLong:
                Interlocked.Increment(ref _totalLost);
                if (WarnOnce("too-long:press")) _hooks.Log.Warn("A bridge button action was too long and was dropped.");
                break;
            case BridgeServer.SendResult.Unavailable:
                Interlocked.Increment(ref _totalLost);
                _hooks.Log.Warn($"Bridge \"{Name}\": the game disconnected before button action \"{name}\" could be sent.");
                _hooks.Post(() => Notifications.Show("The game disconnected before the action could be sent.", NoticeKind.Info));
                break;
        }
        return true;
    }
}
