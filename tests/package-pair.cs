using ImGuiNET;
using Laniakea;
using System.Diagnostics;
using System.Numerics;

// Runs against the independently restored PackageGame.exe in the sibling game folder.
// This is a real two-process named pipe test, without opening a desktop window.
internal static class PackagePair
{
    internal static int Run<T>(LaniakeaApp<T> menu, Func<bool> enabled, bool checkCollections = false) where T : class
    {
        var context = ImGui.CreateContext();
        try
        {
            var io = ImGui.GetIO();
            io.DisplaySize = new Vector2(1920, 1080);
            io.DeltaTime = 1f / 60;
            var backend = new PackageFrame();
            var frame = menu.Attach(backend);
            var initial = enabled();

            var pipe = $"package-smoke-{Guid.NewGuid():N}";
            using var bridge = menu.OpenBridge(pipe);
            bridge.CloseWhenGameExits = false;
            var start = new ProcessStartInfo(Path.GetFullPath("../game/PackageGame.exe", AppContext.BaseDirectory))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };
            start.ArgumentList.Add(pipe);
            start.ArgumentList.Add(initial.ToString());
            if (checkCollections) start.ArgumentList.Add("--collections");
            using var child = Process.Start(start) ?? throw new InvalidOperationException("Could not start the packaged game process.");
            try
            {
                var timer = Stopwatch.StartNew();
                while (!child.HasExited && timer.Elapsed < TimeSpan.FromSeconds(22))
                {
                    backend.ApplyFonts();
                    ImGui.NewFrame();
                    frame.Draw();
                    ImGui.Render();
#if LANIAKEA_HAS_COMPLETE_FRAME
                    frame.CompleteFrame(); // This headless host discards the draw data.
#endif
                    if (menu.Error is { } menuError)
                        throw new InvalidOperationException("Menu failed in the packaged process test.", menuError);
                    Thread.Sleep(10);
                }

                if (!child.HasExited) throw new TimeoutException("The packaged game process never completed.");
                if (child.ExitCode != 0)
                    throw new InvalidOperationException($"Packaged game failed with code {child.ExitCode}: {child.StandardError.ReadToEnd()}");
                if (enabled() == initial)
                    throw new InvalidOperationException("The change from the other process never reached the menu.");
            }
            finally
            {
                if (!child.HasExited)
                {
                    child.Kill(entireProcessTree: true);
                    child.WaitForExit(2000);
                }
            }
        }
        catch (Exception error)
        {
            File.WriteAllText("frame-error.txt", error.ToString());
            return 1;
        }
        finally
        {
            menu.Dispose();
            ImGui.DestroyContext(context);
        }

        if (menu.Error is not { } shutdownError) return 0;
        File.WriteAllText("frame-error.txt", shutdownError.ToString());
        return 1;
    }
}
