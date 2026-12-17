using System.Runtime.InteropServices;
using ImGuiNET;

namespace Laniakea.Overlay;

// Only the standalone overlay polls controllers. An attached ImGui host
// supplies its own navigation events. Never keep a held button across focus.
internal sealed partial class GamepadInput
{
    [StructLayout(LayoutKind.Sequential, Size = 16)]
    private struct State
    {
        public uint Packet;
        public ushort Buttons;
    }

    [LibraryImport("xinput1_4.dll")]
    private static partial uint XInputGetState(uint index, out State state);

    private int _connected = -1;
    private long _nextScan;
    private ushort _buttons;
    private ushort _ignore;
    private bool _ready;

    internal void Update(bool focused)
    {
        var now = Environment.TickCount64;
        if (!focused)
        {
            if (_ready) Feed(false, 0);
            return;
        }

        if (_connected < 0 && now < _nextScan) return;
        if (_connected >= 0 && XInputGetState((uint)_connected, out var state) == 0)
        {
            Feed(true, state.Buttons);
            return;
        }
        if (_connected >= 0) Feed(false, 0);
        _connected = -1;
        _nextScan = now + 1000;
        for (var index = 0; index < 4; index++)
        {
            if (XInputGetState((uint)index, out state) != 0) continue;
            _connected = index;
            Feed(true, state.Buttons);
            break;
        }
    }

    internal void Feed(bool connected, ushort buttons)
    {
        var io = ImGui.GetIO();
        if (connected) io.BackendFlags |= ImGuiBackendFlags.HasGamepad;
        else io.BackendFlags &= ~ImGuiBackendFlags.HasGamepad;
        if (!_ready) _ignore = buttons;
        _ready = connected;
        _ignore &= buttons;
        buttons = connected ? (ushort)(buttons & ~_ignore) : (ushort)0;
        var delta = buttons ^ _buttons;
        if (delta == 0) return;
        _buttons = buttons;
        Send(1, ImGuiKey.GamepadDpadUp);
        Send(2, ImGuiKey.GamepadDpadDown);
        Send(4, ImGuiKey.GamepadDpadLeft);
        Send(8, ImGuiKey.GamepadDpadRight);
        Send(0x1000, ImGuiKey.GamepadFaceDown);
        Send(0x2000, ImGuiKey.GamepadFaceRight);
        Send(0x100, ImGuiKey.GamepadL1);
        Send(0x200, ImGuiKey.GamepadR1);

        void Send(int mask, ImGuiKey key)
        {
            if ((delta & mask) != 0) io.AddKeyEvent(key, (buttons & mask) != 0);
        }
    }
}
