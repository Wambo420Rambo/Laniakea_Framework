using System.Diagnostics;
using System.Numerics;
using ImGuiNET;
using Laniakea.Model;

namespace Laniakea.Benchmarks;

/// <summary>Compare identical rows across active-page section layouts, without a desktop window.</summary>
internal static class ActivePageScenarios
{
    internal static void Run(BenchmarkReport report, bool quick)
    {
        var scenario = new ScenarioResult("C2-headless", "C2. Active-page card layout (headless)");
        report.Scenarios.Add(scenario);
        try
        {
            using var host = new HeadlessHost<LargeSettings>(new(), new LaniakeaOptions
            {
                Title = $"laniakea-active-page-{Guid.NewGuid():N}",
                AutoSave = false,
                ConfigsPage = false,
                ThemePage = false,
                SingleInstance = false,
                StartHidden = true,
            }, new Vector2(1280, 720));

            var model = host.App.Setup.Model;
            var allRows = model.Pages.Where(page => page.Name.StartsWith("Load ", StringComparison.Ordinal))
                .SelectMany(page => page.Sections).SelectMany(section => section.Rows).ToArray();
            if (allRows.Length != 1_000)
                throw new InvalidOperationException($"Expected 1,000 benchmark settings, found {allRows.Length}.");

            foreach (var rowCount in new[] { 100, 1_000 })
            foreach (var sectionCount in new[] { 1, 10 })
            {
                var name = $"Active {rowCount}x{sectionCount}";
                var sections = allRows.Take(rowCount).Chunk(rowCount / sectionCount)
                    .Select((rows, i) => new Section($"Card {i + 1}", Icon.None, 0, rows)).ToArray();
                var page = new Page(name, null, Icon.None, sections);
                model.AddPage(page);
                host.App.ShowPage(name);
                for (var i = 0; i < 300; i++) host.Draw();
                if (host.App.Runtime?.Menu is not { Visible: true } menu || !ReferenceEquals(menu.CurrentPage, page))
                    throw new InvalidOperationException($"Expected the active benchmark page to be {name}.");

                var samples = new long[quick ? 120 : 2_000];
                long vertices = 0;
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (var i = 0; i < samples.Length; i++)
                {
                    var start = Stopwatch.GetTimestamp();
                    host.Draw();
                    samples[i] = Stopwatch.GetTimestamp() - start;
                    vertices += ImGui.GetDrawData().TotalVtxCount;
                }
                var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                if (vertices == 0) throw new InvalidOperationException($"No draw data was produced for {name}.");
                var drawData = ImGui.GetDrawData();
                var offsetCommands = 0;
                for (var i = 0; i < drawData.CmdListsCount; i++)
                {
                    var list = drawData.CmdLists[i];
                    var listOffsets = 0;
                    for (var j = 0; j < list.CmdBuffer.Size; j++)
                        if (list.CmdBuffer[j].ElemCount != 0 && list.CmdBuffer[j].VtxOffset > 0) listOffsets++;
                    if (list.VtxBuffer.Size > 1 << 16 && listOffsets == 0)
                        throw new InvalidOperationException($"A draw list for {name} exceeded 16-bit indices without vertex offsets.");
                    offsetCommands += listOffsets;
                }

                Array.Sort(samples);
                string P(double fraction) => ReportWriter.Number(
                    samples[(int)Math.Ceiling(samples.Length * fraction) - 1] * 1_000_000d / Stopwatch.Frequency, 2);
                scenario.Add($"{rowCount:N0} active rows / {sectionCount} cards",
                    $"{P(.50)} / {P(.95)} / {P(.99)} µs",
                    $"p50 / p95 / p99 headless wall time over {samples.Length} draws; {ReportWriter.PerFrame(bytes / (double)samples.Length)}; {vertices / samples.Length:N0} vertices/frame; {offsetCommands} offset commands in the final frame");
            }
        }
        catch (Exception error)
        {
            scenario.Fail(error.Message);
        }
    }
}
