using System.Diagnostics;

namespace Laniakea.Overlay;

/// <summary>The frame clock <see cref="OverlayLoop"/> reads. Tests replace it so 600 frames run without sleeping.</summary>
internal interface IOverlayClock
{
    /// <summary>Seconds since the last <see cref="Restart"/>.</summary>
    double Seconds { get; }

    /// <summary>Starts measuring the next frame.</summary>
    void Restart();
}

/// <summary>The production clock: a stopped-and-restarted stopwatch.</summary>
internal sealed class StopwatchClock : IOverlayClock
{
    private readonly Stopwatch _watch = Stopwatch.StartNew();

    public double Seconds => _watch.Elapsed.TotalSeconds;

    public void Restart() => _watch.Restart();
}

/// <summary>
/// What <see cref="OverlayLoop"/> needs from Laniakea UI's window, device and ImGui
/// context. <see cref="LaniakeaOverlay"/> is the production host; tests use a fake
/// to run the frame decisions with no window, GPU or sleep.
/// </summary>
internal interface IOverlayLoopHost
{
    /// <summary>True once the window is gone or the backend asked to close.</summary>
    bool Closing { get; }

    /// <summary>Handles every waiting Windows message.</summary>
    void PumpMessages();

    /// <summary>Remakes the device after loss, or returns false while it still needs rebuilding.</summary>
    bool RecoverDevice();

    /// <summary>Applies pending fonts, or returns false if their upload needs device recovery.</summary>
    bool ApplyFonts();

    /// <summary>Places the window on the target. False while there is nothing to draw.</summary>
    bool Follow();

    /// <summary>Sets ImGui's delta, reads input and starts the ImGui frame.</summary>
    void BeginFrame(float deltaSeconds);

    /// <summary>Runs Laniakea UI's frame and ends the ImGui frame.</summary>
    void RenderFrame();

    /// <summary>Whether the frame has no vertices at all.</summary>
    bool IsFrameEmpty { get; }

    /// <summary>Presents the frame. True if it reached the screen.</summary>
    bool DrawFrame();

    /// <summary>Waits a little when there is nothing to draw.</summary>
    void Idle();

    /// <summary>
    /// Runs the menu's queued work while no frame can start (device recovery pending):
    /// a bridge handshake or a <c>Set</c> must not wait for the GPU.
    /// </summary>
    void RunQueuedWork();

    /// <summary>Waits about <paramref name="seconds"/> so a drawn frame doesn't come sooner than the frame-rate cap allows.</summary>
    void Wait(double seconds);
}

/// <summary>
/// Laniakea UI's frame loop, separated from the window and device so it can be driven
/// by tests. It keeps the original skip behaviour: no drawing while the target
/// is minimized or missing, and no presenting an empty frame twice in a row.
/// </summary>
internal sealed class OverlayLoop(IOverlayLoopHost host, IOverlayClock clock, int maxFrameRate = 0)
{
    /// <summary>How long an idle frame waits, in milliseconds.</summary>
    public const int IdleSleepMilliseconds = 15;

    /// <summary>How many frames ran.</summary>
    public int Frames { get; private set; }

    /// <summary>How many frames called <see cref="IOverlayLoopHost.DrawFrame"/>.</summary>
    public int Draws { get; private set; }

    /// <summary>How many frames were skipped without drawing.</summary>
    public int IdleFrames { get; private set; }

    /// <param name="maxFrames">Stop after this many frames; 0 (the default) runs until <see cref="IOverlayLoopHost.Closing"/>.</param>
    public void Run(int maxFrames = 0)
    {
        var lastFrameEmpty = false;
        while (!host.Closing && (maxFrames <= 0 || Frames < maxFrames))
        {
            host.PumpMessages();
            if (host.Closing) break;
            var showing = host.Follow(); // may synchronously resize the swap chain
            if (!host.RecoverDevice() || !host.ApplyFonts()) // recover failures raised during Follow before any frame
            {
                lastFrameEmpty = false;
                host.RunQueuedWork();
                host.Idle();
                clock.Restart();
                continue;
            }

            var delta = Math.Max((float)clock.Seconds, 1e-5f);
            clock.Restart();
            host.BeginFrame(delta);
            host.RenderFrame();
            Frames++;
            if (host.Closing) break;

            if (!showing)
            {
                // No game to draw over: keep running (keys, posted work), draw nothing.
                lastFrameEmpty = false; // and draw the next frame once it is back
                IdleFrames++;
                host.Idle();
                continue;
            }

            var empty = host.IsFrameEmpty;
            if (empty && lastFrameEmpty)
            {
                // The screen already shows an empty frame: don't draw it again.
                IdleFrames++;
                host.Idle();
                continue;
            }

            var drawn = host.DrawFrame();
            if (drawn) Draws++;
            lastFrameEmpty = empty && drawn;

            // Present waits for the monitor; on a 240 Hz screen that alone is 240 frames a second.
            if (drawn && maxFrameRate > 0 && 1.0 / maxFrameRate - clock.Seconds is var rest and > 0)
                host.Wait(rest);
        }
    }
}
