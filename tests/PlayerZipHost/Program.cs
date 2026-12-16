using System.Diagnostics;
using System.Windows.Forms;
using Laniakea.Bridge;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 1) return 2;
        var menu = Path.GetFullPath(args[0]);
        if (!File.Exists(menu))
        {
            Console.Error.WriteLine("Overlay missing: extract the complete player ZIP.");
            return 3;
        }

        using var game = new Form { Text = "Laniakea synthetic game", Width = 900, Height = 650 };
        game.Show();
        Application.DoEvents();

        using var link = LaniakeaLink.Connect("Sample");
        link.Log += Console.WriteLine;
        var start = new ProcessStartInfo(menu)
        {
            WorkingDirectory = Path.GetDirectoryName(menu)!,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(Path.GetFileName(Environment.ProcessPath)!);
        using var overlay = Process.Start(start) ?? throw new InvalidOperationException("Overlay did not start.");
        try
        {
            WaitUntil(() => link.Connected, "Initial Bridge handshake");
            if (link.Get("LogTest") is null || link.Get("LogTest", true))
                throw new InvalidOperationException("The startup handshake did not carry the starter's default toggle.");
            link.Set("LogTest", true);
            WaitUntil(() => link.Get("LogTest", false), "Starter toggle round trip");
            overlay.Kill();
            if (!overlay.WaitForExit(5000)) throw new TimeoutException("Overlay process did not exit.");
            WaitUntil(() => !link.Connected && link.Get("LogTest") is null, "Bridge disconnect", allowExited: true);
            Console.WriteLine("Packaged overlay handshake, toggle round trip, and disconnect passed.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            if (!overlay.HasExited)
            {
                overlay.Kill();
                overlay.WaitForExit(5000);
            }
        }

        void WaitUntil(Func<bool> done, string operation, bool allowExited = false)
        {
            var timer = Stopwatch.StartNew();
            while (timer.Elapsed < TimeSpan.FromSeconds(20))
            {
                Application.DoEvents();
                link.Poll();
                if (done()) return;
                if (overlay.HasExited && !allowExited)
                    throw new InvalidOperationException($"Overlay exited with code {overlay.ExitCode} during {operation}.");
                Thread.Sleep(20);
            }

            throw new TimeoutException($"{operation} did not complete.");
        }
    }
}
