using System.Globalization;
using System.Text;

namespace Laniakea.Benchmarks;

internal sealed record Measurement(string Metric, string Result, string? Detail = null);

internal sealed record Highlight(string Area, string Metric, string Result);

internal sealed class ScenarioResult(string id, string title)
{
    public string Id { get; } = id;
    public string Title { get; } = title;
    public string Status { get; set; } = "ok";
    public List<Measurement> Measurements { get; } = [];
    public List<string> Notes { get; } = [];

    public ScenarioResult Add(string metric, string result, string? detail = null)
    {
        Measurements.Add(new Measurement(metric, result, detail));
        return this;
    }

    public ScenarioResult Skip(string reason)
    {
        Status = "skipped";
        Notes.Add(reason);
        return this;
    }

    public ScenarioResult Fail(string reason)
    {
        Status = "failed";
        Notes.Add(reason);
        return this;
    }
}

internal sealed class BenchmarkReport
{
    public required EnvironmentInfo Environment { get; init; }
    public required DateTimeOffset GeneratedAt { get; init; }
    public bool IncludesDesktop { get; set; }
    public bool IncludesBridge { get; set; }
    public bool Quick { get; set; }
    public int DesktopSeconds { get; set; } = 10;
    public int SoakSeconds { get; set; }
    public List<ScenarioResult> Scenarios { get; } = [];
    public List<Highlight> Highlights { get; } = [];
    public List<string> Notes { get; } = [];

    public void Highlight(string area, string metric, string result) =>
        Highlights.Add(new Highlight(area, metric, result));
}

internal static class ReportWriter
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static string Number(double value, int decimals = 2) =>
        value.ToString("0." + new string('#', Math.Max(0, decimals)), Invariant);

    /// <summary>A rate rounded to three significant figures (83,153.24 → "83,200"): more digits would only be noise between runs.</summary>
    public static string Rate(double value)
    {
        if (!double.IsFinite(value) || value <= 0) return "0";
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)) - 2);
        return (Math.Round(value / magnitude) * magnitude).ToString("#,0", Invariant);
    }

    public static string Bytes(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024) return Number(bytes / 1024d / 1024d / 1024d) + " GiB";
        if (bytes >= 1024L * 1024) return Number(bytes / 1024d / 1024d) + " MiB";
        if (bytes >= 1024) return Number(bytes / 1024d) + " KiB";
        return bytes.ToString(Invariant) + " B";
    }

    public static string PerFrame(double bytes) =>
        bytes < 0.005 ? "0 B/frame" : bytes < 0.1 ? "< 0.1 B/frame" : Number(bytes) + " B/frame";

    public static string Full(BenchmarkReport report)
    {
        var text = new StringBuilder();
        text.AppendLine("# Laniakea UI performance");
        text.AppendLine();
        text.AppendLine("Measured, not estimated: this file is written by `tools/Laniakea.Benchmarks`.");
        text.AppendLine("Run it in Release on the machine you want to describe.");
        text.AppendLine();
        text.AppendLine($"Generated: {report.GeneratedAt:yyyy-MM-dd HH:mm:ss zzz}");
        text.AppendLine();
        text.AppendLine("## Test setup");
        text.AppendLine();
        Conditions(text, report.Environment);
        text.AppendLine();
        text.AppendLine("Run with:");
        text.AppendLine();
        text.AppendLine("```powershell");
        text.AppendLine(Command(report));
        text.AppendLine("```");
        text.AppendLine();
        text.AppendLine("`--desktop` adds the real overlay scenarios; without it the tool measures the");
        text.AppendLine("frame budgets headlessly and the bridge over a real named pipe.");
        text.AppendLine();
        if (report.IncludesDesktop)
        {
            text.AppendLine("Desktop rows use a real DX11 overlay window. Headless rows draw the same menu into");
            text.AppendLine("ImGui at 1920 × 1080 with a fake backend and a 300-frame warm-up. Astra and Wayfinder");
            text.AppendLine("run with their real custom layouts and sample code. Bridge rows use a real named pipe");
            text.AppendLine("between `LaniakeaBridge` and `LaniakeaLink`.");
        }
        else
        {
            text.AppendLine("This run is headless: the frames were drawn into ImGui at 1920 × 1080 with a fake");
            text.AppendLine("backend and a 300-frame warm-up; the bridge used a real named pipe. Add `--desktop`");
            text.AppendLine("for the real overlay numbers.");
        }

        text.AppendLine();

        if (report.Highlights.Count > 0)
        {
            text.AppendLine("## Summary");
            text.AppendLine();
            text.AppendLine("| Area | Metric | Result |");
            text.AppendLine("|---|---|---|");
            foreach (var highlight in report.Highlights)
                text.AppendLine($"| {Escape(highlight.Area)} | {Escape(highlight.Metric)} | {Escape(highlight.Result)} |");
            text.AppendLine();
        }

        foreach (var scenario in report.Scenarios)
        {
            text.AppendLine($"## {scenario.Title}");
            text.AppendLine();
            if (scenario.Status != "ok")
                text.AppendLine($"Status: **{scenario.Status}**");
            foreach (var measurement in scenario.Measurements)
            {
                text.Append("- **").Append(measurement.Metric).Append(":** ").Append(measurement.Result);
                if (measurement.Detail is { Length: > 0 }) text.Append(" — ").Append(measurement.Detail);
                text.AppendLine();
            }

            foreach (var note in scenario.Notes)
                text.Append("- ").AppendLine(note);
            text.AppendLine();
        }

        if (report.Notes.Count > 0)
        {
            text.AppendLine("## Notes");
            text.AppendLine();
            foreach (var note in report.Notes) text.Append("- ").AppendLine(note);
            text.AppendLine();
        }

        return text.ToString().Replace("\r\n", "\n");
    }

    /// <summary>The block that replaces <!-- performance:start --> … <!-- performance:end --> in the README.</summary>
    public static string Readme(BenchmarkReport report)
    {
        var text = new StringBuilder();
        text.AppendLine("### Measured performance");
        text.AppendLine();
        text.AppendLine($"Measured {report.GeneratedAt:yyyy-MM-dd HH:mm:ss zzz} at `{report.Environment.Source}`.");
        text.AppendLine("These are measurements from `tools/Laniakea.Benchmarks`, not targets. They depend on");
        text.AppendLine("the machine, the resolution and the GPU; run the tool on yours to compare.");
        text.AppendLine();
        text.AppendLine("| Area | Metric | Result |");
        text.AppendLine("|---|---|---|");
        foreach (var highlight in report.Highlights)
            text.AppendLine($"| {Escape(highlight.Area)} | {Escape(highlight.Metric)} | {Escape(highlight.Result)} |");
        text.AppendLine();
        text.AppendLine("Process CPU, RAM and thread counts cover the whole process (runtime, DX11 and the");
        text.AppendLine("driver included). Overlay ticks are subject to the display and the configured `MaxFrameRate`");
        text.AppendLine("(120 by default); headless frame timings do not include presentation.");
        if (report.IncludesDesktop)
        {
            text.AppendLine("Desktop rows use a real DX11 overlay; frame rows are headless at 1920 × 1080 with a");
            text.AppendLine("300-frame warm-up. Astra and Wayfinder run with their own layouts and sample code.");
            text.AppendLine("The bridge rows use a real named pipe.");
        }
        else
        {
            text.AppendLine("This run is headless (a fake backend at 1920 × 1080); add `--desktop` for the real");
            text.AppendLine("overlay numbers.");
        }

        text.AppendLine("The 1,000-row menu draws one page (100 rows) at a time, as a real menu does; the model holds all 1,000.");
        text.AppendLine("Allocation rows show the worst page and the 20-changes-per-frame load next to the quiet numbers;");
        text.AppendLine("the custom samples (Astra, Wayfinder) allocate in their own drawing code, not in Laniakea UI's.");
        if (report.IncludesBridge && report.SoakSeconds == 0)
            text.AppendLine("No long bridge run in this report; `--soak 600` adds the memory over a ten-minute session.");
        text.AppendLine();
        text.AppendLine("<details>");
        text.AppendLine("<summary>Test setup</summary>");
        text.AppendLine();
        Conditions(text, report.Environment);
        text.AppendLine();
        text.AppendLine("</details>");
        text.AppendLine();
        text.AppendLine("Reproduce with `" + Command(report) + "`.");
        text.AppendLine("The full run, including every scenario and its notes, is in [PERFORMANCE.md](PERFORMANCE.md).");
        return text.ToString().Replace("\r\n", "\n");
    }

    private static string Command(BenchmarkReport report) =>
        "dotnet run -c Release --project tools/Laniakea.Benchmarks --" +
        (report.IncludesDesktop ? $" --desktop --seconds {report.DesktopSeconds}" : "") +
        (report.Quick ? " --quick" : "") +
        (!report.IncludesBridge ? " --no-bridge" : report.SoakSeconds > 0 ? $" --soak {report.SoakSeconds}" : "") +
        " --out PERFORMANCE.md --write-readme";

    private static void Conditions(StringBuilder text, EnvironmentInfo environment)
    {
        text.AppendLine("| | |");
        text.AppendLine("|---|---|");
        text.AppendLine($"| CPU | {Escape(environment.Cpu.Trim())} |");
        text.AppendLine($"| GPU | {Escape(environment.Gpu)} |");
        if (environment.RamBytes > 0) text.AppendLine($"| RAM | {Bytes((long)environment.RamBytes)} |");
        text.AppendLine($"| Display | {environment.ScreenWidth} × {environment.ScreenHeight}" +
            (environment.RefreshHz > 0 ? $" @ {environment.RefreshHz} Hz" : "") + " |");
        text.AppendLine($"| OS | {Escape(environment.Os)} |");
        text.AppendLine($"| Runtime | {Escape(environment.Framework)}, {environment.Architecture}, {environment.LogicalProcessors} logical cores |");
        text.AppendLine($"| Build | {Escape(environment.Build)} |");
        text.AppendLine($"| Source | {Escape(environment.Source)} |");
    }

    /// <summary>Replaces the generated block in the README, keeping everything around it byte for byte.</summary>
    public static bool UpdateReadme(string path, string block)
    {
        const string start = "<!-- performance:start -->";
        const string end = "<!-- performance:end -->";
        var text = File.ReadAllText(path);
        var from = text.IndexOf(start, StringComparison.Ordinal);
        var to = text.IndexOf(end, StringComparison.Ordinal);
        if (from < 0 || to < from) return false;
        var before = text[..(from + start.Length)];
        var after = text[to..];
        var result = (before + "\n\n" + block.TrimEnd() + "\n\n" + after).Replace("\r\n", "\n");
        File.WriteAllText(path, result);
        return true;
    }

    private static string Escape(string value) => value.Replace("|", "\\|");
}
