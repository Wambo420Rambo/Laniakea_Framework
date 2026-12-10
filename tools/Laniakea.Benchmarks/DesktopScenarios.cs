using System.Diagnostics;
using System.Numerics;
using Laniakea.Customization.Astra;
using Laniakea.Customization.Wayfinder;
using Laniakea.Rendering;

namespace Laniakea.Benchmarks;

/// <summary>A, B and C on the real desktop: a DX11 overlay window, sampled from outside the render thread.</summary>
internal static class DesktopScenarios
{
    public static void Run(BenchmarkReport report, int seconds, bool quick)
    {
        var duration = TimeSpan.FromSeconds(quick ? Math.Min(seconds, 2) : seconds);
        var idle = new ScenarioResult("A-desktop", "A. Hidden overlay on the desktop");
        report.Scenarios.Add(idle);
        var open = new ScenarioResult("B-desktop", "B. Open sample menu on the desktop");
        report.Scenarios.Add(open);

        var settings = new Settings();
        var options = new LaniakeaOptions
        {
            Title = $"laniakea-bench-desktop-{Guid.NewGuid():N}",
            Theme = SampleTheme.Value,
            AutoSave = false,
            ConfigsPage = false,
            ThemePage = false,
            SingleInstance = false,
            StartHidden = true,
            ShowInTaskbar = false,
        };
        var app = LaniakeaMenu.Create(settings, options);
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        var baselineThreads = process.Threads.Count;
        var baselineWorkingSet = process.WorkingSet64;
        long frames = 0;
        app.Frame += () => Interlocked.Increment(ref frames);
        try
        {
            app.Start();
            if (!Settle(app, () => Volatile.Read(ref frames), idle)) return;

            var hidden = ProcessSampler.Measure(duration, () => Volatile.Read(ref frames));
            AddWindowSample(idle, hidden);
            idle.Add("Threads over baseline", $"+{hidden.Threads - baselineThreads}",
                $"baseline {baselineThreads} before the overlay; the rest is .NET, DX11 and the driver");
            idle.Add("Working set over baseline", ReportWriter.Bytes(hidden.WorkingSetBytes - baselineWorkingSet));
            report.Highlight("Idle overlay", "CPU (process)", ReportWriter.Number(hidden.CpuPercentOfAllCores, 2) + " %");
            report.Highlight("Idle overlay", "Working set (process)", ReportWriter.Bytes(hidden.WorkingSetBytes));
            report.Highlight("Idle overlay", "GPU (3D)", double.IsFinite(hidden.GpuPercentAverage) ? ReportWriter.Number(hidden.GpuPercentAverage, 1) + " %" : "n/a");
            report.Highlight("Idle overlay", "Threads (process)", $"{hidden.Threads} (+{hidden.Threads - baselineThreads} over baseline)");
            report.Highlight("Idle overlay", "UI loop ticks (menu hidden)", ReportWriter.Number(hidden.FramesPerSecond, 1) + " /s");

            app.Visible = true;
            Thread.Sleep(750);
            var shown = ProcessSampler.Measure(duration, () => Volatile.Read(ref frames));
            open.Add("Menu", $"{app.Pages.Names.Count} pages, {app.Setup.Model.AllRows.Count} rows",
                $"{app.Setup.Model.Pages.Sum(page => page.Sections.Count)} sections");
            AddWindowSample(open, shown);
            open.Add("Working set over idle", ReportWriter.Bytes(shown.WorkingSetBytes - hidden.WorkingSetBytes));
            open.Add("Managed heap over idle", ReportWriter.Bytes(shown.ManagedHeapBytes - hidden.ManagedHeapBytes));
            report.Highlight("Sample menu", "UI loop ticks", ReportWriter.Number(shown.FramesPerSecond, 1) + " /s");
            report.Highlight("Sample menu", "Process CPU", ReportWriter.Number(shown.CpuPercentOfAllCores, 2) + " %");
        }
        catch (Exception error)
        {
            if (idle.Measurements.Count == 0) idle.Skip("The desktop overlay didn't start: " + error.Message);
            if (open.Measurements.Count == 0) open.Skip("The desktop overlay didn't start: " + error.Message);
        }
        finally
        {
            Stop(app, idle);
            Stop(app, open);
            app.Dispose();
        }

        Large(report, seconds, quick);
        CustomMenus(report, seconds, quick);
    }

    private static void CustomMenus(BenchmarkReport report, int seconds, bool quick)
    {
        RunCustom(report, "B2-desktop", "B2. Astra custom menu on the desktop", "Astra (custom)",
            folder => AstraMenu.Create(folder), seconds, quick);
        RunCustom(report, "B3-desktop", "B3. Wayfinder custom menu on the desktop", "Wayfinder (custom)",
            folder => WayfinderMenu.Create(folder), seconds, quick);
    }

    private static void RunCustom<TSettings>(BenchmarkReport report, string id, string title, string area,
        Func<string, LaniakeaApp<TSettings>> create, int seconds, bool quick) where TSettings : class
    {
        var scenario = new ScenarioResult(id, title);
        report.Scenarios.Add(scenario);
        var folder = Path.Combine(Path.GetTempPath(), $"laniakea-bench-{id}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        LaniakeaApp<TSettings>? app = null;
        try
        {
            app = create(folder);
            long frames = 0;
            app.Frame += () => Interlocked.Increment(ref frames);
            app.Start();
            if (!Settle(app, () => Volatile.Read(ref frames), scenario)) return;
            Thread.Sleep(750);
            var sample = ProcessSampler.Measure(TimeSpan.FromSeconds(quick ? 2 : seconds), () => Volatile.Read(ref frames));
            scenario.Add("Menu", $"{app.Setup.Model.Pages.Count} pages, {app.Setup.Model.AllRows.Count} rows",
                $"{app.Setup.Model.Pages.Sum(page => page.Sections.Count)} sections, {app.Panels.Names.Count} HUD panels");
            AddWindowSample(scenario, sample);
            report.Highlight(area, "UI loop ticks", ReportWriter.Number(sample.FramesPerSecond, 1) + " /s");
            report.Highlight(area, "Process CPU", ReportWriter.Number(sample.CpuPercentOfAllCores, 2) + " %");
        }
        catch (Exception error)
        {
            scenario.Skip("The custom menu didn't start: " + error.Message);
        }
        finally
        {
            if (app is not null)
            {
                Stop(app, scenario);
                app.Dispose();
            }

            try
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The settings writer is done; a locked file is not worth failing the benchmark.
            }
        }
    }

    private static void Large(BenchmarkReport report, int seconds, bool quick)
    {
        var scenario = new ScenarioResult("C-desktop", "C. Large menu under load on the desktop");
        report.Scenarios.Add(scenario);
        var settings = new LargeSettings();
        var options = new LaniakeaOptions
        {
            Title = $"laniakea-bench-large-{Guid.NewGuid():N}",
            Theme = Themes.Dark,
            AutoSave = false,
            ConfigsPage = false,
            ThemePage = false,
            SingleInstance = false,
            StartHidden = false,
            ShowInTaskbar = false,
        };
        var app = LaniakeaMenu.Create(settings, options);
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        var baselineThreads = process.Threads.Count;
        var baselineWorkingSet = process.WorkingSet64;
        long frames = 0;
        var handles = new[]
        {
            app.Setting(s => s.S0001), app.Setting(s => s.S0002), app.Setting(s => s.S0003),
            app.Setting(s => s.S0004), app.Setting(s => s.S0005), app.Setting(s => s.S0006),
            app.Setting(s => s.S0007), app.Setting(s => s.S0008), app.Setting(s => s.S0009),
            app.Setting(s => s.S0010), app.Setting(s => s.S0011), app.Setting(s => s.S0012),
            app.Setting(s => s.S0013), app.Setting(s => s.S0014), app.Setting(s => s.S0015),
            app.Setting(s => s.S0016), app.Setting(s => s.S0017), app.Setting(s => s.S0018),
            app.Setting(s => s.S0019), app.Setting(s => s.S0020),
        };
        app.Frame += () =>
        {
            var frame = Interlocked.Increment(ref frames);
            for (var i = 0; i < handles.Length; i++) handles[i].Set((frame * 7 + i * 13) % 100);
            if (frame % 60 == 0) LaniakeaMenu.Notify("HUD notification");
        };
        for (var i = 0; i < 4; i++)
        {
            var index = i;
            var label = "HUD " + (index + 1);
            var panel = app.Panels.Add($"HUD {index + 1}", ui =>
            {
                var area = ui.Next(ui.Width);
                var painter = ui.Painter;
                painter.Fill(area, ui.Theme.Surface with { W = 0.85f }, 6f);
                painter.CircleFill(area.Center, Math.Min(area.W, area.H) * 0.35f, ui.Theme.Accent with { W = 0.35f }, 32);
                ui.Text(label);
            }, new Vector2(24 + index * 250, 160), new Vector2(220, 140));
            panel.Visible = true;
            panel.ShowsWhenClosed = true;
        }

        try
        {
            app.Start();
            if (!Settle(app, () => Volatile.Read(ref frames), scenario)) return;
            Thread.Sleep(1000);
            var sample = ProcessSampler.Measure(TimeSpan.FromSeconds(quick ? 2 : seconds), () => Volatile.Read(ref frames));
            scenario.Add("Menu", $"{app.Setup.Model.Pages.Count} pages, {app.Setup.Model.Pages.Sum(page => page.Sections.Count)} sections, {app.Setup.Model.AllRows.Count} rows",
                "4 HUD panels, 20 setting changes per frame (Value 1–20, all on the page on screen, \"Load 01\": the costly case, since only the open page is drawn), a notification every second");
            scenario.Add("UI loop ticks", ReportWriter.Number(sample.FramesPerSecond, 1) + " /s");
            AddWindowSample(scenario, sample);
            process.Refresh();
            scenario.Add("Threads over baseline", $"+{sample.Threads - baselineThreads}", $"baseline {baselineThreads} before this menu");
            scenario.Add("Working set over baseline", ReportWriter.Bytes(sample.WorkingSetBytes - baselineWorkingSet));
            report.Highlight("Large menu", "UI loop ticks", ReportWriter.Number(sample.FramesPerSecond, 1) + " /s");
            report.Highlight("Large menu", "Process CPU", ReportWriter.Number(sample.CpuPercentOfAllCores, 2) + " %");
            report.Highlight("Large menu", "GPU (3D)", double.IsFinite(sample.GpuPercentAverage) ? ReportWriter.Number(sample.GpuPercentAverage, 1) + " %" : "n/a");
        }
        catch (Exception error)
        {
            scenario.Skip("The desktop overlay didn't start: " + error.Message);
        }
        finally
        {
            Stop(app, scenario);
            app.Dispose();
        }
    }

    private static void AddWindowSample(ScenarioResult scenario, WindowSample sample)
    {
        scenario.Add("Sampled for", ReportWriter.Number(sample.Seconds, 1) + " s");
        scenario.Add("CPU", ReportWriter.Number(sample.CpuPercentOfAllCores, 2) + " %", "whole process, normalized to all logical cores");
        scenario.Add("GPU (3D)", double.IsFinite(sample.GpuPercentAverage)
            ? $"{ReportWriter.Number(sample.GpuPercentAverage, 1)} % avg, {ReportWriter.Number(sample.GpuPercentMax, 1)} % max"
            : "n/a", "sum of this process's 3D engine instances");
        scenario.Add("Working set", ReportWriter.Bytes(sample.WorkingSetBytes));
        scenario.Add("Private bytes", ReportWriter.Bytes(sample.PrivateBytes));
        scenario.Add("Managed heap", ReportWriter.Bytes(sample.ManagedHeapBytes));
        scenario.Add("Threads", sample.Threads.ToString(), "median over the sample");
        scenario.Add("Threads max", sample.ThreadsMax.ToString());
        scenario.Add("Thread pool threads", ThreadPool.ThreadCount.ToString(), "the rest of the process is the runtime, DX11 and the driver");
        scenario.Add("Handles", sample.Handles.ToString());
        scenario.Add("UI loop ticks", ReportWriter.Number(sample.FramesPerSecond, 1) + " /s",
            "LaniakeaApp.Frame events; includes idle frames that draw nothing");
        scenario.Add("Allocations", ReportWriter.Number(sample.AllocatedMegabytesPerSecond, 2) + " MiB/s", "whole process");
    }

    private static bool Settle<TSettings>(LaniakeaApp<TSettings> app, Func<long> frames, ScenarioResult scenario)
        where TSettings : class
    {
        var deadline = Environment.TickCount64 + 8000;
        while (frames() < 5 && Environment.TickCount64 < deadline && app.Error is null) Thread.Sleep(50);
        if (app.Error is { } error)
        {
            scenario.Skip("The overlay reported an error: " + error.Message);
            return false;
        }

        if (frames() < 5)
        {
            scenario.Skip("The overlay produced no frames (no interactive desktop or DX11 device).");
            return false;
        }

        return true;
    }

    private static void Stop<TSettings>(LaniakeaApp<TSettings> app, ScenarioResult scenario) where TSettings : class
    {
        try
        {
            if (app.IsRunning)
            {
                app.Stop();
                if (!app.Closed.Wait(TimeSpan.FromSeconds(8)))
                    scenario.Notes.Add("The overlay did not close within 8 seconds.");
            }
        }
        catch (Exception error)
        {
            scenario.Notes.Add("Closing the overlay failed: " + error.Message);
        }
    }
}
