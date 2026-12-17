using System.Globalization;
using System.Text;

namespace Laniakea.Benchmarks;

internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var options = CommandLine.Parse(args);
        if (options.Help)
        {
            Console.WriteLine(CommandLine.HelpText);
            return 0;
        }

        var root = CommandLine.FindRepositoryRoot();
        var report = new BenchmarkReport
        {
            Environment = EnvironmentInfo.Capture(root),
            GeneratedAt = DateTimeOffset.Now,
            IncludesDesktop = options.Desktop,
            DesktopSeconds = options.Seconds,
            SoakSeconds = options.NoBridge ? 0 : options.SoakSeconds,
            Quick = options.Quick,
            IncludesBridge = !options.NoBridge,
        };

        if (options.Desktop)
        {
            // The desktop scenarios run first: their RAM and thread numbers describe
            // the overlay, not the benchmark's earlier headless contexts.
            Console.Error.WriteLine("Laniakea benchmarks: desktop scenarios A/B/C (a real overlay window)...");
            DesktopScenarios.Run(report, options.Seconds, options.Quick);
            Console.Error.WriteLine("Laniakea benchmarks: headless scenarios A/B/C...");
        }
        else
        {
            Console.Error.WriteLine("Laniakea benchmarks: headless scenarios A/B/C...");
        }

        HeadlessScenarios.Run(report, options.Quick);
        if (!options.NoBridge)
        {
            Console.Error.WriteLine("Laniakea benchmarks: bridge scenario D...");
            BridgeScenarios.Run(report, options.Quick, options.SoakSeconds);
        }

        if (!options.Desktop)
        {
            report.Notes.Add("The desktop scenarios were not run. Add `--desktop` on an interactive Windows session for the real overlay numbers (idle CPU/RAM/GPU/threads, FPS).");
        }

        report.Notes.Add("Headless frame rows are the best of three runs (the fastest filters a GC pause or another process); allocations are per frame after a 300-frame warm-up.");
        report.Notes.Add("Interaction percentiles use every timed sample after warm-up. Search measures the index with all results. The PNG row measures decoding only. Snapshot, idle and import rows include a headless frame.");
        report.Notes.Add("Desktop CPU, RAM and thread counts are for the whole process, including .NET, DX11 and the GPU driver. GPU is the process's `engtype_3D` counter and is `n/a` when the driver does not publish it.");
        if (options.Desktop)
            report.Notes.Add("The desktop scenarios run one after another in one process: the working set of a later menu (B2, B3) includes what the earlier ones left in the runtime. Compare the \"over baseline\" rows, not the absolute numbers, between menus.");
        report.Notes.Add("Thread counts vary with the driver and the session; the report shows the median over the sample and the count before the overlay started.");

        var markdown = ReportWriter.Full(report);
        Console.WriteLine(markdown);

        if (options.Out is { Length: > 0 } output)
        {
            var path = Path.GetFullPath(output, root ?? Directory.GetCurrentDirectory());
            File.WriteAllText(path, markdown);
            Console.Error.WriteLine("Wrote " + path);
        }
        else if (options.WriteReadme && root is not null)
        {
            var path = Path.Combine(root, "PERFORMANCE.md");
            File.WriteAllText(path, markdown);
            Console.Error.WriteLine("Wrote " + path);
        }

        if (options.WriteReadme)
        {
            if (!options.Desktop)
                Console.Error.WriteLine("Warning: --write-readme without --desktop writes a README block without the real-overlay numbers.");
            if (root is null)
            {
                Console.Error.WriteLine("Could not find Laniakea.slnx; the README was not updated.");
            }
            else
            {
                var readme = Path.Combine(root, "README.md");
                if (ReportWriter.UpdateReadme(readme, ReportWriter.Readme(report)))
                    Console.Error.WriteLine("Updated " + readme);
                else
                    Console.Error.WriteLine("README.md has no <!-- performance:start --> / <!-- performance:end --> markers.");
            }
        }

        return report.Scenarios.Any(scenario => scenario.Status == "failed") ? 1 : 0;
    }
}

internal sealed record CommandLine(
    bool Desktop,
    bool WriteReadme,
    bool NoBridge,
    bool Quick,
    int Seconds,
    int SoakSeconds,
    string? Out,
    bool Help)
{
    public const string HelpText = """
        Laniakea UI benchmarks

          dotnet run -c Release --project tools/Laniakea.Benchmarks -- [options]

        Options:
          --desktop        also run the real overlay scenarios (needs an interactive desktop)
          --seconds <n>    seconds per desktop sample (default 5)
          --out <path>     write the full Markdown report to a file
          --write-readme   update the generated block in README.md and write PERFORMANCE.md
          --soak <n>       also run the bridge for n seconds at a game's pace and report the memory (e.g. 600)
          --no-bridge      skip scenario D
          --quick          shorter runs, for a smoke test
          --help           this text

        Without --desktop the tool measures the hidden/open/large frame budgets
        headlessly and the bridge over a real named pipe.
        """;

    public static CommandLine Parse(string[] args)
    {
        var desktop = false;
        var writeReadme = false;
        var noBridge = false;
        var quick = false;
        var seconds = 5;
        var soak = 0;
        string? output = null;
        var help = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--desktop": desktop = true; break;
                case "--write-readme": writeReadme = true; break;
                case "--no-bridge": noBridge = true; break;
                case "--quick": quick = true; break;
                case "--help" or "-h" or "/?": help = true; break;
                case "--seconds":
                    if (++i >= args.Length || !int.TryParse(args[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out seconds) || seconds < 1)
                        throw new ArgumentException("--seconds needs a whole number of at least 1.");
                    break;
                case "--soak":
                    if (++i >= args.Length || !int.TryParse(args[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out soak) || soak < 1)
                        throw new ArgumentException("--soak needs a whole number of seconds, at least 1.");
                    break;
                case "--out":
                    if (++i >= args.Length || string.IsNullOrWhiteSpace(args[i]))
                        throw new ArgumentException("--out needs a path.");
                    output = args[i];
                    break;
                default:
                    throw new ArgumentException($"Unknown argument \"{args[i]}\". Use --help.");
            }
        }

        return new CommandLine(desktop, writeReadme, noBridge, quick, seconds, soak, output, help);
    }

    /// <summary>The folder with Laniakea.slnx, walking up from the binary; null when run from somewhere else.</summary>
    public static string? FindRepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Laniakea.slnx"))) return folder.FullName;
            folder = folder.Parent;
        }

        return null;
    }
}
