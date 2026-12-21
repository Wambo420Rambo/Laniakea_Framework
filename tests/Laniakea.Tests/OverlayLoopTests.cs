using Laniakea.Overlay;

namespace Laniakea.Tests;

/// <summary>
/// Drives <see cref="OverlayLoop"/> with a fake host and clock: no window, no
/// GPU and no sleeps. This is the seam used by the real overlay tests.
/// </summary>
[Trait(TestCategories.Name, TestCategories.Windows)]
public sealed class OverlayLoopTests
{
    private sealed class FakeHost : IOverlayLoopHost
    {
        public bool Closing { get; set; }
        public bool Showing { get; set; } = true;
        public bool Empty { get; set; }
        public bool DrawResult { get; set; } = true;
        public int CloseAfterRender { get; set; } = -1;
        public int Pumps, Recoveries, Fonts, Follows, Begins, Renders, Draws, Idles;
        public int Devices = 1; // the first device; RecoverDevice makes a new one after a loss
        public bool DeviceLost { get; set; }
        public bool LoseDeviceInFollow { get; set; }
        public bool LoseDeviceInFonts { get; set; }
        public int FailRecoveries { get; set; }
        public int FailDraws { get; set; } = -1; // the first N draws fail, then drawing works again
        public readonly List<float> Deltas = [];

        public void PumpMessages() => Pumps++;

        public bool RecoverDevice()
        {
            Recoveries++;
            if (DeviceLost)
            {
                if (FailRecoveries > 0) { FailRecoveries--; return false; }
                DeviceLost = false;
                Devices++;
            }
            return true;
        }

        public bool ApplyFonts()
        {
            Fonts++;
            Assert.False(DeviceLost);
            if (!LoseDeviceInFonts || Fonts != 1) return true;
            DeviceLost = true;
            return false;
        }

        public bool Follow()
        {
            Follows++;
            if (LoseDeviceInFollow && Follows == 1) DeviceLost = true;
            return Showing;
        }

        public void BeginFrame(float deltaSeconds)
        {
            Assert.False(DeviceLost);
            Begins++;
            Deltas.Add(deltaSeconds);
        }

        public void RenderFrame()
        {
            Renders++;
            if (CloseAfterRender >= 0 && Renders >= CloseAfterRender) Closing = true;
        }

        public bool IsFrameEmpty => Empty;

        public bool DrawFrame()
        {
            Draws++;
            if (FailDraws > 0)
            {
                FailDraws--;
                DeviceLost = true;
                return false;
            }

            if (!DrawResult) DeviceLost = true;
            return DrawResult;
        }

        public void Idle() => Idles++;

        public int QueuedRuns;
        public void RunQueuedWork() => QueuedRuns++;

        public readonly List<double> Waits = [];
        public void Wait(double seconds) => Waits.Add(seconds);
    }

    private sealed class ManualClock : IOverlayClock
    {
        public double Seconds { get; set; }
        public int Restarts { get; private set; }

        public void Restart() => Restarts++;
    }

    private sealed class ResettingClock : IOverlayClock
    {
        public double Seconds { get; set; }
        public int Restarts { get; private set; }

        public void Restart()
        {
            Restarts++;
            Seconds = 0;
        }
    }

    [Fact]
    public void Six_hundred_idle_frames_run_without_a_window()
    {
        var host = new FakeHost { Showing = false };
        var loop = new OverlayLoop(host, new ManualClock());

        loop.Run(600);

        Assert.Equal(600, loop.Frames);
        Assert.Equal(600, host.Renders);
        Assert.Equal(0, loop.Draws);
        Assert.Equal(600, loop.IdleFrames);
    }

    [Fact]
    public void An_empty_frame_is_presented_once_then_skipped()
    {
        var host = new FakeHost { Showing = true, Empty = true, DrawResult = true };
        var loop = new OverlayLoop(host, new ManualClock());

        loop.Run(5);

        Assert.Equal(5, loop.Frames);
        Assert.Equal(1, loop.Draws);
        Assert.Equal(4, loop.IdleFrames);
    }

    [Fact]
    public void A_frame_with_vertices_is_drawn_every_time()
    {
        var host = new FakeHost { Showing = true, Empty = false };
        var loop = new OverlayLoop(host, new ManualClock());

        loop.Run(3);

        Assert.Equal(3, loop.Draws);
        Assert.Equal(0, loop.IdleFrames);
    }

    [Fact]
    public void A_lost_device_is_remade_and_the_loop_keeps_drawing()
    {
        var host = new FakeHost { Showing = true, Empty = false, FailDraws = 1 };
        var loop = new OverlayLoop(host, new ManualClock());

        loop.Run(4);

        Assert.Equal(4, loop.Frames);
        Assert.Equal(2, host.Devices); // one failure, one remake
        Assert.Equal(3, loop.Draws); // the three frames after the failed one
        Assert.False(host.DeviceLost);
    }

    [Fact]
    public void A_resize_during_follow_recovers_before_the_same_frame_begins()
    {
        var host = new FakeHost { LoseDeviceInFollow = true };
        var loop = new OverlayLoop(host, new ManualClock());

        loop.Run(1);

        Assert.Equal(2, host.Devices);
        Assert.Equal(1, loop.Draws);
    }

    [Fact]
    public void A_failed_font_upload_skips_the_frame_and_retries_after_recovery()
    {
        var host = new FakeHost { LoseDeviceInFonts = true };
        var loop = new OverlayLoop(host, new ManualClock());

        loop.Run(1);

        Assert.Equal(2, host.Pumps);
        Assert.Equal(2, host.Devices);
        Assert.Equal(2, host.Fonts);
        Assert.Equal(1, host.Begins);
        Assert.Equal(1, loop.Draws);
    }

    [Fact]
    public void A_pending_rebuild_pumps_again_without_uploading_fonts_or_beginning_a_frame()
    {
        var host = new FakeHost { DeviceLost = true, FailRecoveries = 1 };
        new OverlayLoop(host, new ManualClock()).Run(maxFrames: 1);

        Assert.Equal(2, host.Pumps);
        Assert.Equal(2, host.Recoveries);
        Assert.Equal(1, host.Idles);
        Assert.Equal(1, host.Fonts);
        Assert.Equal(1, host.Begins);
        Assert.Equal(1, host.Draws);
        Assert.Equal(1, host.QueuedRuns); // queued work (a bridge handshake) doesn't wait for the device
    }

    [Fact]
    public void A_recovery_wait_does_not_inflate_the_next_frame_delta()
    {
        var host = new FakeHost { DeviceLost = true, FailRecoveries = 1 };
        var clock = new ResettingClock { Seconds = 5 };
        var loop = new OverlayLoop(host, clock);

        loop.Run(maxFrames: 1);

        Assert.Equal(1, loop.Frames);
        Assert.Equal(1, host.Idles);
        Assert.Equal(1, host.Begins);
        Assert.True(host.Deltas[0] < 0.001f, $"Delta after recovery was {host.Deltas[0]} s.");
    }

    [Fact]
    public void Closing_stops_the_loop_after_the_frame_that_asked()
    {
        var host = new FakeHost { CloseAfterRender = 3 };
        var loop = new OverlayLoop(host, new ManualClock());

        loop.Run(600);

        Assert.Equal(3, loop.Frames);
        Assert.Equal(3, host.Renders);
    }

    [Fact]
    public void Delta_time_is_never_zero()
    {
        var host = new FakeHost { Showing = false };
        var clock = new ManualClock { Seconds = 0 };
        var loop = new OverlayLoop(host, clock);

        loop.Run(2);

        Assert.Equal(2, host.Deltas.Count);
        Assert.All(host.Deltas, delta => Assert.True(delta >= 1e-5f));
    }

    [Fact]
    public void A_frame_faster_than_the_cap_waits_for_the_rest_of_its_time()
    {
        var host = new FakeHost();
        var clock = new ManualClock { Seconds = 0.002 }; // the frame took 2 ms
        new OverlayLoop(host, clock, maxFrameRate: 100).Run(3);

        Assert.Equal(3, host.Waits.Count);
        Assert.All(host.Waits, wait => Assert.Equal(0.008, wait, 6));
    }

    [Fact]
    public void No_cap_or_a_slow_frame_never_waits()
    {
        var uncapped = new FakeHost();
        new OverlayLoop(uncapped, new ManualClock { Seconds = 0.002 }).Run(3);
        Assert.Empty(uncapped.Waits);

        var slow = new FakeHost();
        new OverlayLoop(slow, new ManualClock { Seconds = 0.02 }, maxFrameRate: 100).Run(3);
        Assert.Empty(slow.Waits);
    }

    [Fact]
    public void A_frame_that_was_not_drawn_does_not_wait()
    {
        var host = new FakeHost { Showing = false };
        new OverlayLoop(host, new ManualClock { Seconds = 0.002 }, maxFrameRate: 100).Run(3);
        Assert.Empty(host.Waits);
    }

    [Fact]
    public void The_high_resolution_wait_returns_on_supported_windows()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17134)) return;
        Assert.True(Native.Delay(0.005));
    }
}
