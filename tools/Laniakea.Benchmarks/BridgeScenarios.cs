using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Text;
using Laniakea.Bridge;

namespace Laniakea.Benchmarks;

/// <summary>D: the named-pipe bridge, measured end to end.</summary>
internal static class BridgeScenarios
{
    public static void Run(BenchmarkReport report, bool quick, int soakSeconds = 0)
    {
        var scenario = new ScenarioResult("D-bridge", "D. Bridge over a named pipe");
        report.Scenarios.Add(scenario);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var heapBefore = GC.GetTotalMemory(forceFullCollection: true);
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        var threadsBefore = process.Threads.Count;
        var workingSetBefore = process.WorkingSet64;

        try
        {
            var name = "bench-" + Guid.NewGuid().ToString("N")[..10];
            var options = new LaniakeaOptions
            {
                Title = $"laniakea-bench-bridge-{Guid.NewGuid():N}",
                AutoSave = false,
                ConfigsPage = false,
                ThemePage = false,
                SingleInstance = false,
                StartHidden = true,
            };
            using var host = new HeadlessHost<BridgeSettings>(new BridgeSettings(), options);
            host.App.Visible = false;
            using var bridge = host.App.OpenBridge(name);
            bridge.CloseWhenGameExits = false;
            bridge.QueueSize = 200_000;

            var link = LaniakeaLink.Connect(name);
            try
            {
                Measure(scenario, report, host, bridge, link, quick);

                process.Refresh();
                scenario.Add("Working set over baseline", ReportWriter.Bytes(Math.Max(0, process.WorkingSet64 - workingSetBefore)));
                scenario.Add("Threads", $"{process.Threads.Count} (+{process.Threads.Count - threadsBefore} over baseline)",
                    "menu, bridge server, bridge send, link, link send");
                scenario.Add("Managed heap over baseline", ReportWriter.Bytes(Math.Max(0, GC.GetTotalMemory(forceFullCollection: true) - heapBefore)),
                    "after every bridge run");

                if (soakSeconds > 0) Soak(scenario, report, host, link, soakSeconds);
                else scenario.Notes.Add("No long run this time: add `--soak <seconds>` (for example 600) for the memory over a long session.");
            }
            finally
            {
                // The raw client in QueueFull must be the only connection.
                link.Dispose();
            }

            QueueFull(scenario, host, bridge, name, quick);
        }
        catch (Exception error)
        {
            scenario.Fail(error.Message);
        }
    }

    private static void Measure(ScenarioResult scenario, BenchmarkReport report, HeadlessHost<BridgeSettings> host, LaniakeaBridge bridge, LaniakeaLink link, bool quick)
    {
        WaitUntil(() => bridge.Connected && link.Connected, host);
        var value = host.App.Setting(s => s.Value);

        // Warm the send/receive paths and the JIT.
        for (var i = 0; i < (quick ? 100 : 500); i++)
        {
            value.Set(i);
            host.Draw();
            link.Poll();
        }

        var iterations = quick ? 300 : 2000;
        var latencies = new double[iterations];
        for (var i = 0; i < iterations; i++)
        {
            var next = 1_000 + i;
            var start = Stopwatch.GetTimestamp();
            value.Set(next);
            var deadline = Environment.TickCount64 + 5000;
            while (link.Get("Value", -1) != next)
            {
                host.Draw();
                link.Poll();
                if (Environment.TickCount64 > deadline) throw new TimeoutException("A setting never reached the game side.");
            }

            latencies[i] = (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency;
        }

        Array.Sort(latencies);
        scenario.Add("Latency P50", ReportWriter.Number(Percentile(latencies, 0.50), 3) + " ms",
            $"{iterations} changes, Set on the menu to Get on the game side");
        scenario.Add("Latency P95", ReportWriter.Number(Percentile(latencies, 0.95), 3) + " ms");
        scenario.Add("Latency P99", ReportWriter.Number(Percentile(latencies, 0.99), 3) + " ms");
        scenario.Add("Latency min / max", $"{ReportWriter.Number(latencies[0], 3)} / {ReportWriter.Number(latencies[^1], 3)} ms",
            "the worst single change: Set waits for the next headless frame, and a GC pause or the OS scheduler lands here");

        var menuMessages = quick ? 5000 : 20_000;
        const int burstBase = 100_000; // disjoint from warm-up and latency submissions
        var observed = new bool[menuMessages];
        var observedCount = 0;
        link.Changed += Observe;
        void Observe(string key, string text)
        {
            if (key != "Value" || !int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)) return;
            var slot = value - (burstBase + 1);
            if ((uint)slot >= (uint)observed.Length || observed[slot]) return;
            observed[slot] = true;
            observedCount++;
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var allocatedStart = GC.GetTotalAllocatedBytes(precise: false);
        var clock = Stopwatch.StartNew();
        for (var i = 1; i <= menuMessages; i++) value.Set(burstBase + i);
        host.Draw(); // the first frame starts draining queued changes
        var firstFrame = clock.Elapsed.TotalMilliseconds;
        WaitUntil(() =>
        {
            link.Poll();
            return link.Get("Value", -1) == burstBase + menuMessages;
        }, host);
        var menuSeconds = clock.Elapsed.TotalSeconds;
        var menuBytes = GC.GetTotalAllocatedBytes(precise: false) - allocatedStart;
        scenario.Add("Menu to game offered rate", ReportWriter.Rate(menuMessages / menuSeconds) + " msg/s",
            $"{menuMessages} submitted; first draw finished {ReportWriter.Number(firstFrame, 1)} ms after submission started. Rate ends at final value, not verified per-message delivery.");
        scenario.Add("Menu to game cost per submitted change", ReportWriter.Number(menuBytes / (double)menuMessages) + " B/msg",
            "whole-process allocations through the final value, divided by submissions");

        WaitUntil(() =>
        {
            link.Poll();
            return observed[^1];
        }, host);
        link.Changed -= Observe;
        scenario.Add("Menu to game observed callbacks", $"{observedCount:N0} / {menuMessages:N0}",
            "distinct submitted IDs seen by the game Changed callback through the final ID; missing IDs are not necessarily dropped on the wire");

        var gameMessages = quick ? 5000 : 20_000;
        var publishClock = Stopwatch.StartNew();
        const int batch = 256; // under the link's 1,024 outgoing slots, so Publish doesn't have to drop
        for (var start = 0; start < gameMessages; start += batch)
        {
            var end = Math.Min(start + batch, gameMessages);
            for (var i = start + 1; i <= end; i++) link.Publish("Ping", i);
            var deadline = Environment.TickCount64 + 5000;
            while (int.Parse(bridge.Value("Ping") ?? "0", CultureInfo.InvariantCulture) < end)
            {
                if (Environment.TickCount64 > deadline) throw new TimeoutException("A published value never reached the menu side.");
                Thread.SpinWait(200);
            }
        }

        var publishSeconds = publishClock.Elapsed.TotalSeconds;
        scenario.Add("Game to menu offered rate", ReportWriter.Rate(gameMessages / publishSeconds) + " msg/s",
            $"{gameMessages} submissions in {batch}-line batches; only each final value is verified");

        report.Highlight("Bridge", "Latency P50", ReportWriter.Number(Percentile(latencies, 0.50), 3) + " ms");
        report.Highlight("Bridge", "Latency P95", ReportWriter.Number(Percentile(latencies, 0.95), 3) + " ms");
        report.Highlight("Bridge", "Latency P99", ReportWriter.Number(Percentile(latencies, 0.99), 3) + " ms");
        report.Highlight("Bridge", "Latency max", ReportWriter.Number(latencies[^1], 3) + " ms");
        report.Highlight("Bridge", "Offered rate (menu→game)", ReportWriter.Rate(menuMessages / menuSeconds) + " msg/s");
    }

    /// <summary>
    /// A long session at a game's pace: 60 frames a second, 20 settings changed and
    /// 5 values published every frame. Samples the working set and the managed heap
    /// once a second; a heap that keeps growing after a full GC is a leak.
    /// </summary>
    private static void Soak(ScenarioResult scenario, BenchmarkReport report, HeadlessHost<BridgeSettings> host, LaniakeaLink link, int seconds)
    {
        var value = host.App.Setting(s => s.Value);
        using var process = Process.GetCurrentProcess();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var heapStart = GC.GetTotalMemory(forceFullCollection: true);
        process.Refresh();
        var workingSetStart = process.WorkingSet64;
        var workingSetMax = workingSetStart;
        var heapSamples = new List<(double Seconds, long Heap)>(seconds + 1) { (0, GC.GetTotalMemory(false)) };

        long menuMessages = 0, gameMessages = 0, frames = 0;
        var frameTicks = Stopwatch.Frequency / 60;
        var clock = Stopwatch.StartNew();
        var nextFrame = clock.ElapsedTicks;
        var nextSample = 1;
        var counter = 0;
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            for (var i = 0; i < 20; i++) value.Set(++counter % 100_000);
            menuMessages += 20;
            for (var i = 0; i < 5; i++) link.Publish("Ping", counter + i);
            gameMessages += 5;
            host.Draw();
            link.Poll();
            frames++;

            if (clock.Elapsed.TotalSeconds >= nextSample)
            {
                process.Refresh();
                workingSetMax = Math.Max(workingSetMax, process.WorkingSet64);
                heapSamples.Add((clock.Elapsed.TotalSeconds, GC.GetTotalMemory(false)));
                nextSample++;
            }

            nextFrame += frameTicks;
            var wait = (nextFrame - clock.ElapsedTicks) * 1000 / Stopwatch.Frequency;
            if (wait > 1) Thread.Sleep((int)wait - 1);
            while (clock.ElapsedTicks < nextFrame) Thread.SpinWait(50);
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var heapEnd = GC.GetTotalMemory(forceFullCollection: true);
        process.Refresh();
        var workingSetEnd = process.WorkingSet64;
        var slope = Slope(heapSamples); // bytes per second, of the heap between collections

        scenario.Add("Long run", $"{seconds} s, {frames} frames",
            $"{menuMessages.ToString("N0", CultureInfo.InvariantCulture)} changes offered menu→game and {gameMessages.ToString("N0", CultureInfo.InvariantCulture)} values offered game→menu at a target of 60 frames/s");
        scenario.Add("Long run: managed heap after full GC", $"{ReportWriter.Bytes(heapStart)} → {ReportWriter.Bytes(heapEnd)}",
            $"{(heapEnd >= heapStart ? "+" : "−")}{ReportWriter.Bytes(Math.Abs(heapEnd - heapStart))} over the run");
        scenario.Add("Long run: working set", $"{ReportWriter.Bytes(workingSetStart)} → {ReportWriter.Bytes(workingSetEnd)}",
            $"max {ReportWriter.Bytes(workingSetMax)}");
        scenario.Add("Long run: heap trend", ReportWriter.Number(slope * 60 / 1024d, 1) + " KiB/min",
            "least-squares slope of the heap sampled once a second (garbage between collections included)");
        report.Highlight("Bridge", $"Managed heap after {seconds} s", $"{(heapEnd >= heapStart ? "+" : "−")}{ReportWriter.Bytes(Math.Abs(heapEnd - heapStart))}");
    }

    private static double Slope(List<(double X, long Y)> points)
    {
        if (points.Count < 2) return 0;
        var meanX = points.Average(p => p.X);
        var meanY = points.Average(p => (double)p.Y);
        double top = 0, bottom = 0;
        foreach (var (x, y) in points)
        {
            top += (x - meanX) * (y - meanY);
            bottom += (x - meanX) * (x - meanX);
        }

        return bottom == 0 ? 0 : top / bottom;
    }

    /// <summary>A client that says hello and then never reads: the queue and the pipe fill, lines drop, and the menu logs it.</summary>
    private static void QueueFull(ScenarioResult scenario, HeadlessHost<BridgeSettings> host, LaniakeaBridge bridge, string name, bool quick)
    {
        try
        {
            // The connected link goes away first; the raw client below takes its place.
            bridge.QueueSize = 64;
            var deadline = Environment.TickCount64 + 5000;
            while (bridge.Connected && Environment.TickCount64 < deadline) Thread.Sleep(5);

            using var pipe = new NamedPipeClientStream(".", Wire.PipeName(name), PipeDirection.InOut, PipeOptions.Asynchronous);
            pipe.Connect(5000);
            var hello = Encoding.UTF8.GetBytes(Wire.Line(Wire.Hello, Wire.Protocol.ToString(CultureInfo.InvariantCulture),
                Environment.ProcessId.ToString(CultureInfo.InvariantCulture)) + "\n");
            pipe.Write(hello, 0, hello.Length);
            pipe.Flush();
            var connected = Environment.TickCount64 + 5000;
            while (!bridge.Connected && Environment.TickCount64 < connected) Thread.Sleep(5);

            var value = host.App.Setting(s => s.Value);
            var messages = quick ? 2000 : 10_000;
            var allocated = GC.GetTotalAllocatedBytes(precise: false);
            var clock = Stopwatch.StartNew();
            for (var i = 1; i <= messages; i++) value.Set(i);
            host.Draw();
            var elapsed = clock.Elapsed.TotalMilliseconds;
            var bytes = GC.GetTotalAllocatedBytes(precise: false) - allocated;
            var waited = Environment.TickCount64 + 3000;
            var logged = false;
            while (!logged && Environment.TickCount64 < waited)
            {
                host.Draw();
                logged = host.App.Log.Entries.Any(entry => entry.Text.Contains("stopped reading"));
                Thread.Sleep(5);
            }

            if (!logged) scenario.Notes.Add("The bounded queue did not report a drop in this run.");
            scenario.Add("Full queue (64), 10k changes", ReportWriter.Number(elapsed, 1) + " ms",
                $"{ReportWriter.Number(bytes / 1024d)} KiB allocated; drop logged: {(logged ? "yes" : "no")}");
            scenario.Notes.Add("The full-queue run only checks that the bounded queue stays bounded and reports the drop; the resync itself is covered by BridgeRobustnessTests.");
        }
        catch (Exception error)
        {
            scenario.Notes.Add("Full-queue run skipped: " + error.Message);
        }
    }

    private static double Percentile(double[] sorted, double percentile)
    {
        if (sorted.Length == 0) return 0;
        var index = (int)Math.Ceiling(percentile * sorted.Length) - 1;
        return sorted[Math.Clamp(index, 0, sorted.Length - 1)];
    }

    private static void WaitUntil(Func<bool> condition, HeadlessHost<BridgeSettings> host)
    {
        var deadline = Environment.TickCount64 + 10_000;
        while (!condition())
        {
            host.Draw();
            if (Environment.TickCount64 > deadline) throw new TimeoutException("The bridge did not reach the expected state.");
            Thread.SpinWait(200);
        }
    }
}
