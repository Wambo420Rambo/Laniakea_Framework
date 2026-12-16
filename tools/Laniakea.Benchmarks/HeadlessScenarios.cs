using System.Numerics;
using Laniakea.Customization.Astra;
using Laniakea.Customization.Wayfinder;
using Laniakea.Rendering;

namespace Laniakea.Benchmarks;

/// <summary>Scenarios A, B and C without a window: frame CPU, allocations and GC counts.</summary>
internal static class HeadlessScenarios
{
    public static void Run(BenchmarkReport report, bool quick)
    {
        Idle(report, quick);
        SampleMenu(report, quick);
        Astra(report, quick);
        Wayfinder(report, quick);
        LargeMenu(report, quick);
        ActivePageScenarios.Run(report, quick);
    }

    private static LaniakeaOptions Options(string title, Theme? theme = null) => new()
    {
        Title = title,
        Theme = theme ?? Themes.Dark,
        AutoSave = false,
        ConfigsPage = false,
        ThemePage = false,
        SingleInstance = false,
        StartHidden = true,
    };

    private static string Title(string name) => $"laniakea-bench-{name}-{Guid.NewGuid():N}";

    private static void Idle(BenchmarkReport report, bool quick)
    {
        var scenario = new ScenarioResult("A-headless", "A. Hidden menu (headless)");
        report.Scenarios.Add(scenario);
        try
        {
            using var host = new HeadlessHost<SmallSettings>(new SmallSettings(), Options(Title("idle")));
            host.App.Visible = false;
            var frames = quick ? 1000 : 10_000;
            var measure = host.MeasureBest(300, frames);

            scenario.Add("Frame CPU", ReportWriter.Number(measure.CpuMillisecondsPerFrame, 4) + " ms");
            scenario.Add("Wall time", ReportWriter.Number(measure.WallMillisecondsPerFrame, 4) + " ms");
            scenario.Add("Allocations", ReportWriter.PerFrame(measure.BytesPerFrame));
            scenario.Add("GC collections", $"{measure.Gen0Collections} / {measure.Gen1Collections} / {measure.Gen2Collections}",
                $"gen 0/1/2 over {frames} frames");
            scenario.Add("One-core load at 60 fps", "≈ " + ReportWriter.Number(measure.CpuMillisecondsPerFrame * 6, 3) + " %",
                "frame CPU × 60, as a share of one core");
        }
        catch (Exception error)
        {
            scenario.Fail(error.Message);
        }
    }

    private static void SampleMenu(BenchmarkReport report, bool quick)
    {
        var scenario = new ScenarioResult("B-headless", "B. Open sample menu (headless)");
        report.Scenarios.Add(scenario);
        try
        {
            using var host = new HeadlessHost<Settings>(new Settings(), Options(Title("menu"), SampleTheme.Value));
            MeasureMenu(report, scenario, host, quick, "Sample menu",
                "The sample's Overlay page has a label that builds a new string on every read; a small non-zero allocation there is the sample's code, not Laniakea UI's drawing.");
        }
        catch (Exception error)
        {
            scenario.Fail(error.Message);
        }
    }

    private static void Astra(BenchmarkReport report, bool quick)
    {
        var scenario = new ScenarioResult("B-astra", "B2. Astra custom menu (headless)");
        report.Scenarios.Add(scenario);
        var folder = TempFolder("astra");
        try
        {
            using var host = HeadlessHost<AstraSettings>.For(() => AstraMenu.Create(folder));
            MeasureMenu(report, scenario, host, quick, "Astra (custom)",
                "Astra replaces the standard window with AstraLayout, draws its own sidebar and controls, and changes its theme from the settings. Its drawing code allocates some strings and lists of its own; the rows are the whole menu.",
                highlightAllocations: false);
        }
        catch (Exception error)
        {
            scenario.Fail(error.Message);
        }
        finally
        {
            DeleteFolder(folder);
        }
    }

    private static void Wayfinder(BenchmarkReport report, bool quick)
    {
        var scenario = new ScenarioResult("B-wayfinder", "B3. Wayfinder custom menu (headless)");
        report.Scenarios.Add(scenario);
        var folder = TempFolder("wayfinder");
        try
        {
            using var host = HeadlessHost<WayfinderSettings>.For(() => WayfinderMenu.Create(folder));
            MeasureMenu(report, scenario, host, quick, "Wayfinder (custom)",
                "Wayfinder mixes attribute pages with hand-drawn pages, a table, a chart, custom controls and HUD panels. Its chart and live values allocate in the sample's own code; the rows are the whole menu.",
                highlightAllocations: false);
        }
        catch (Exception error)
        {
            scenario.Fail(error.Message);
        }
        finally
        {
            DeleteFolder(folder);
        }
    }

    private static void MeasureMenu<TSettings>(BenchmarkReport report, ScenarioResult scenario, HeadlessHost<TSettings> host,
        bool quick, string area, string note, bool highlightAllocations = true) where TSettings : class
    {
        host.App.Visible = true;
        var pages = host.App.Pages.Names;
        var model = host.App.Setup.Model;
        var rows = model.AllRows.Count;
        var sections = model.Pages.Sum(page => page.Sections.Count);
        CountControls(model, out var sliders, out var toggles, out var dropdowns, out var other);
        scenario.Add("Menu", $"{pages.Count} pages, {sections} sections, {rows} rows",
            $"{sliders} sliders, {toggles} toggles, {dropdowns} dropdowns, {other} other");
        if (host.App.Panels.Names.Count > 0)
            scenario.Add("HUD panels", host.App.Panels.Names.Count.ToString(), "drawn with the menu open");
        scenario.Notes.Add(note);

        var warmup = 300;
        var frames = quick ? 60 : 1000;
        var total = new List<(string Page, FrameMeasurement Measure)>();
        foreach (var page in pages)
        {
            host.App.ShowPage(page);
            total.Add((page, host.MeasureBest(warmup, frames)));
        }

        var worstCpu = total.MaxBy(item => item.Measure.CpuMillisecondsPerFrame);
        var worstAlloc = total.MaxBy(item => item.Measure.BytesPerFrame);
        var totalGc = total.Sum(item => item.Measure.Gen0Collections + item.Measure.Gen1Collections + item.Measure.Gen2Collections);
        scenario.Add("Frame CPU, worst page", ReportWriter.Number(worstCpu.Measure.CpuMillisecondsPerFrame, 4) + " ms",
            $"page \"{worstCpu.Page}\"");
        scenario.Add("Frame CPU, median page", ReportWriter.Number(Median(total.Select(item => item.Measure.CpuMillisecondsPerFrame)), 4) + " ms");
        scenario.Add("Allocations, worst page", ReportWriter.PerFrame(worstAlloc.Measure.BytesPerFrame),
            $"page \"{worstAlloc.Page}\"");
        scenario.Add("Allocations, median page", ReportWriter.PerFrame(Median(total.Select(item => item.Measure.BytesPerFrame))));
        scenario.Add("GC collections", totalGc.ToString(), $"gen 0/1/2 over {pages.Count * frames} frames");
        scenario.Add("Wall time", ReportWriter.Number(total.Average(item => item.Measure.WallMillisecondsPerFrame), 4) + " ms");

        report.Highlight(area, $"Frame CPU (worst of {pages.Count} pages)",
            ReportWriter.Number(worstCpu.Measure.CpuMillisecondsPerFrame, 3) + " ms");
        // Both the median and the worst page go into the summary: a median alone
        // would hide a page (or a custom layout) that allocates every frame.
        report.Highlight(area, "Allocations (median page)", ReportWriter.PerFrame(Median(total.Select(item => item.Measure.BytesPerFrame))));
        report.Highlight(area, "Allocations (worst page)", ReportWriter.PerFrame(worstAlloc.Measure.BytesPerFrame) + $" — \"{worstAlloc.Page}\"");
        if (!highlightAllocations)
            scenario.Notes.Add("The allocations above are mostly the sample's own drawing code; the summary still shows them so nothing is hidden.");

        foreach (var (page, measure) in total)
            scenario.Notes.Add($"`{page}`: {ReportWriter.Number(measure.CpuMillisecondsPerFrame, 3)} ms, {ReportWriter.PerFrame(measure.BytesPerFrame)}");
    }

    private static string TempFolder(string name)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"laniakea-bench-{name}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static void DeleteFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The settings writer is done; a locked file here is not worth failing the benchmark.
        }
    }

    private static void LargeMenu(BenchmarkReport report, bool quick)
    {
        var scenario = new ScenarioResult("C-headless", "C. Large menu under load (headless)");
        report.Scenarios.Add(scenario);
        try
        {
            var settings = new LargeSettings();
            using var host = new HeadlessHost<LargeSettings>(settings, Options(Title("large")));
            host.App.Visible = true;

            for (var i = 0; i < 4; i++)
            {
                var index = i;
                var label = "HUD " + (index + 1);
                var panel = host.App.Panels.Add($"HUD {index + 1}", ui =>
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

            var model = host.App.Setup.Model;
            var rows = model.AllRows.Count;
            var sections = model.Pages.Sum(page => page.Sections.Count);
            CountControls(model, out var sliders, out var toggles, out var dropdowns, out var other);
            scenario.Add("Menu", $"{model.Pages.Count} pages, {sections} sections, {rows} rows",
                $"{sliders} sliders, {toggles} toggles, {dropdowns} dropdowns, {other} other");
            scenario.Add("HUD panels", "4", "all visible, drawing every frame");

            host.App.ShowPage("Load 01");
            var warmup = 300;
            var frames = quick ? 120 : 2000;

            var staticFrame = host.MeasureBest(warmup, frames);
            scenario.Add("Static frame CPU", ReportWriter.Number(staticFrame.CpuMillisecondsPerFrame, 4) + " ms",
                $"{model.Pages[0].Sections.Sum(section => section.Rows.Count)} active rows on the first page ({rows} rows total)");
            scenario.Add("Static allocations", ReportWriter.PerFrame(staticFrame.BytesPerFrame));
            scenario.Add("Static GC collections", Gc(staticFrame, frames));

            var handles = new[]
            {
                host.App.Setting(s => s.S0001), host.App.Setting(s => s.S0002), host.App.Setting(s => s.S0003),
                host.App.Setting(s => s.S0004), host.App.Setting(s => s.S0005), host.App.Setting(s => s.S0006),
                host.App.Setting(s => s.S0007), host.App.Setting(s => s.S0008), host.App.Setting(s => s.S0009),
                host.App.Setting(s => s.S0010), host.App.Setting(s => s.S0011), host.App.Setting(s => s.S0012),
                host.App.Setting(s => s.S0013), host.App.Setting(s => s.S0014), host.App.Setting(s => s.S0015),
                host.App.Setting(s => s.S0016), host.App.Setting(s => s.S0017), host.App.Setting(s => s.S0018),
                host.App.Setting(s => s.S0019), host.App.Setting(s => s.S0020),
            };
            var dynamicFrame = host.MeasureBest(warmup, frames, i =>
            {
                for (var j = 0; j < handles.Length; j++) handles[j].Set((i * 7 + j * 13) % 100);
                if (i % 60 == 0) LaniakeaMenu.Notify("HUD notification");
            });
            scenario.Add("20 changes per frame, CPU", ReportWriter.Number(dynamicFrame.CpuMillisecondsPerFrame, 4) + " ms");
            scenario.Add("20 changes per frame, allocations", ReportWriter.PerFrame(dynamicFrame.BytesPerFrame),
                "Value 1–20 on the page on screen (\"Load 01\"); includes the Set queue's closures, not only drawing");
            scenario.Add("20 changes per frame, GC", Gc(dynamicFrame, frames));

            var pageNames = Enumerable.Range(1, 10).Select(number => $"Load {number:00}").ToArray();
            var switching = host.MeasureBest(warmup, frames, i =>
            {
                if (i % 30 == 0) host.App.ShowPage(pageNames[(i / 30) % pageNames.Length]);
            });
            scenario.Add("Page switch every 30 frames, CPU", ReportWriter.Number(switching.CpuMillisecondsPerFrame, 4) + " ms");
            scenario.Add("Page switch every 30 frames, GC", Gc(switching, frames));

            InteractionBenchmarks.Measure(scenario, host, quick);

            report.Highlight("Large menu", $"Frame CPU ({model.Pages[0].Sections.Sum(section => section.Rows.Count)} active-page rows)", ReportWriter.Number(staticFrame.CpuMillisecondsPerFrame, 3) + " ms");
            report.Highlight("Large menu", "Allocations (static)", ReportWriter.PerFrame(staticFrame.BytesPerFrame));
            report.Highlight("Large menu", "GC collections (static)", Gc(staticFrame, frames));
            report.Highlight("Large menu", "Frame CPU (20 changes/frame)", ReportWriter.Number(dynamicFrame.CpuMillisecondsPerFrame, 3) + " ms");
            report.Highlight("Large menu", "Allocations (20 changes/frame)", ReportWriter.PerFrame(dynamicFrame.BytesPerFrame));
            report.Highlight("Large menu", "GC collections (20 changes/frame)", Gc(dynamicFrame, frames));
        }
        catch (Exception error)
        {
            scenario.Fail(error.Message);
        }
    }

    private static string Gc(FrameMeasurement measure, int frames) =>
        $"{measure.Gen0Collections} / {measure.Gen1Collections} / {measure.Gen2Collections} over {frames} frames";

    private static double Median(IEnumerable<double> values)
    {
        var ordered = values.Order().ToArray();
        if (ordered.Length == 0) return 0;
        return ordered.Length % 2 == 1 ? ordered[ordered.Length / 2] : (ordered[ordered.Length / 2 - 1] + ordered[ordered.Length / 2]) / 2;
    }

    private static void CountControls(Laniakea.Model.MenuModel model, out int sliders, out int toggles, out int dropdowns, out int other)
    {
        sliders = toggles = dropdowns = other = 0;
        foreach (var row in model.AllRows)
        {
            var name = row.Control.GetType().Name;
            if (name.Contains("Slider", StringComparison.Ordinal)) sliders++;
            else if (name.Contains("Toggle", StringComparison.Ordinal)) toggles++;
            else if (name.Contains("Dropdown", StringComparison.Ordinal)) dropdowns++;
            else other++;
        }
    }
}
