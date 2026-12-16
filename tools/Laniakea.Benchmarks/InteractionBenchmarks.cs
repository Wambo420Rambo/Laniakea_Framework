using System.Diagnostics;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Benchmarks;

internal static class InteractionBenchmarks
{
    internal static void Measure(ScenarioResult scenario, HeadlessHost<LargeSettings> host, bool quick)
    {
        var count = quick ? 100 : 1000;
        var index = new SearchIndex(host.App.Setup.Model, host.App.Setup.Context);
        Sample("Idle frame", count, _ => host.Draw());
        Sample("Search · repeated", count, _ => index.Find("Value", int.MaxValue));
        string[] queries = ["V", "Va", "Val", "Valu", "Value", "Value 1", "Value 12", "Value 123"];
        Sample("Search · typing", count, i => index.Find(queries[i % queries.Length], int.MaxValue));
        var setting = host.App.Setting(s => s.S0001);
        Sample("Live update and snapshot", count, i =>
        {
            setting.Set(i % 100);
            host.Draw();
            _ = host.App.Snapshot();
        });
        var code = host.App.Config.ToCode();
        Sample("Import and draw", quick ? 20 : 100, i =>
        {
            setting.Set(i % 100);
            host.App.Config.FromCode(code);
            host.Draw();
        });
        // Use an embedded one-pixel PNG. NullBackend does no GPU work.
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        Sample("Decode 1×1 PNG", count, _ => PictureDecoder.Read(png));

        void Sample(string name, int frames, Action<int> action)
        {
            for (var i = 0; i < 20; i++) action(i);
            var times = new long[frames];
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < frames; i++)
            {
                var start = Stopwatch.GetTimestamp();
                action(i);
                times[i] = Stopwatch.GetTimestamp() - start;
            }
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Array.Sort(times);
            string Percentile(double p) =>
                ReportWriter.Number(times[(int)Math.Ceiling(p * frames) - 1] * 1_000_000d / Stopwatch.Frequency, 2);
            scenario.Add(name, $"{Percentile(.50)} / {Percentile(.95)} / {Percentile(.99)} µs",
                $"P50 / P95 / P99 over {frames} samples, {allocated / frames} B/op on the calling thread");
        }
    }
}
