using System;
using System.Collections.Generic;

namespace Laniakea.Bridge;

public sealed partial class LaniakeaLink
{
    // One line from the menu. False: the menu speaks another protocol, so the connection is dropped.
    private bool Receive(List<string> fields, ref StartupPhase phase, Session session)
    {
        var message = fields.At(0);
        if (message == Wire.Beat) return true; // a protocol-4 menu is alive; nothing else to do
        // Initial settings and menu visibility may arrive before ready; actions may not.
        if ((phase == StartupPhase.Hello && message != Wire.Hello && message != Wire.Error) ||
            (message == Wire.Hello && phase != StartupPhase.Hello) ||
            (message == Wire.Ready && phase != StartupPhase.Settings))
        {
            _problem = "The menu did not start the bridge correctly. Restart the menu and game.";
            Warn("startup-order", _problem);
            return false;
        }
        switch (message)
        {
            case Wire.Hello:
                if (!Wire.TryVersion(fields.At(1), out var menuVersion))
                {
                    _problem = "The menu didn't start the bridge correctly. Restart the menu and game.";
                    Warn("bad-hello", "This link refused the menu: invalid bridge hello.");
                    return false;
                }
                if (!Wire.Supports(menuVersion))
                {
                    _problem = Wire.VersionMismatchMessage;
                    Warn("version:" + menuVersion, $"This link refused the menu: menu protocol {menuVersion}, game plugin speaks protocols {Wire.MinProtocol} to {Wire.Protocol}. " + _problem);
                    return false;
                }

                // "ready" is what turns the features on.
                session.MenuVersion = menuVersion;
                phase = StartupPhase.Settings;
                _problem = null;
                break;
            case Wire.Ready:
                int count;
                lock (_gate)
                {
                    _warned.Clear();
                    _missing.Clear();
                    _warnedBytes = _missingBytes = 0;
                    count = _values.Count;
                    _readySession = session;
                }

                phase = StartupPhase.Ready;
                _saidWaiting = false;
                Say($"Connected to the menu's bridge \"{_name}\" ({count} settings).");
                Queue(CallbackKind.Lifecycle, () => Deliver(MenuConnected));
                if (_menuOpen) Queue(CallbackKind.Lifecycle, () => Deliver(MenuToggled, true));
                break;
            case Wire.Partial:
                _incomplete = true;
                break;
            case Wire.Set:
                var (name, value) = (fields.At(1), fields.At(2));
                bool accepted;
                lock (_gate)
                {
                    var warned = _saidSettingLimit;
                    accepted = Store(name, value);
                    if (!warned && _saidSettingLimit) session.Outgoing.TryAdd(Wire.Partial, null);
                }
                if (accepted && phase == StartupPhase.Ready) QueueChanged(name, value);
                break;
            case Wire.Press:
                // A compatible menu may queue a press while sending its initial settings.
                // Discard it rather than running it early or dropping the connection.
                if (phase != StartupPhase.Ready || !LineFramer.ValidName(fields.At(1))) break;
                ButtonSubscription[] actions;
                lock (_gate) actions = _buttons.TryGetValue(fields.At(1), out var list) ? list.ToArray() : Array.Empty<ButtonSubscription>();
                if (actions.Length == 0) Unhandled(fields.At(1));
                foreach (var action in actions) QueuePress(action.Run);
                break;
            case Wire.Menu:
                if (fields.At(1) is not (Wire.Open or Wire.Closed)) break;
                var open = fields.At(1) == Wire.Open;
                var changed = open != _menuOpen;
                _menuOpen = open;
                if (phase == StartupPhase.Ready && changed) Queue(CallbackKind.Lifecycle, () => Deliver(MenuToggled, open));
                break;
            case Wire.Refused:
                var (refused, reason) = (fields.At(1), fields.At(2));
                if (LineFramer.ValidName(refused)) Warn("no:" + refused, $"Set(\"{refused}\"): the menu refused it: {LineFramer.Preview(reason)}.");
                break;
            case Wire.Error:
                _problem = LineFramer.Preview(fields.At(1), 1024);
                Warn("refused:" + _problem, "The menu refused the connection: " + _problem);
                return false;
        }

        return true;
    }
}
