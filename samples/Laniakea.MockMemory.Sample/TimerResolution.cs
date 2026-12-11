using System.Runtime.InteropServices;

namespace MockMemory;

/// <summary>
/// Asks Windows for 1 ms timer resolution while it is held, so <c>Thread.Sleep(1)</c> waits
/// about 1 ms instead of a whole 15.6 ms timer tick. Since Windows 10 2004 this only
/// affects this program. Without it the sample's loops ran at ~32 updates a second.
/// </summary>
internal sealed class TimerResolution : IDisposable
{
    private bool _held;

    private TimerResolution() => _held = timeBeginPeriod(1) == 0;

    public static TimerResolution Fine() => new();

    public void Dispose()
    {
        if (!_held) return;
        _held = false;
        timeEndPeriod(1);
    }

    [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint period);
    [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint period);
}
