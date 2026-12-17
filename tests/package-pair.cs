using ImGuiNET;
using Laniakea;
using Laniakea.Bridge;
using System.Diagnostics;
using System.Numerics;

// Compiled into a temporary copy of the template by package-smoke.ps1. Both sides
// come from the checked feed, not ProjectReferences or duplicated wire constants.
internal static class PackagePair
{
    internal static int Run<T>(LaniakeaApp<T> menu, Func<bool> enabled) where T : class
    {
        const string setting = "Enabled"; // generated template's toggle
        var context = ImGui.CreateContext();
        try
        {
            var io = ImGui.GetIO();
            io.DisplaySize = new Vector2(1920, 1080);
            io.DeltaTime = 1f / 60;
            var backend = new PackageFrame();
            var frame = menu.Attach(backend);

            var pipe = $"package-smoke-{Guid.NewGuid():N}";
            var bridge = menu.OpenBridge(pipe);
            using var link = LaniakeaLink.Connect(pipe);
            PumpUntil(() => link.Connected, "Bridge did not reach ready");

            var initial = enabled();
            if (link.Get(setting, !initial) != initial)
                throw new InvalidOperationException("The initial menu setting did not reach the game-side package.");

            link.Set(setting, !initial);
            PumpUntil(() => enabled() != initial && link.Get(setting, initial) != initial,
                "The game-side change did not reach the menu and return over Bridge");
            return 0;

            void PumpUntil(Func<bool> done, string failure)
            {
                var timer = Stopwatch.StartNew();
                do
                {
                    backend.ApplyFonts();
                    ImGui.NewFrame();
                    frame.Draw();
                    ImGui.Render();
                    link.Poll();

                    if (menu.Error is { } menuError)
                        throw new InvalidOperationException($"Menu failed: {menuError}");
                    if (link.Problem is { } problem)
                        throw new InvalidOperationException($"{failure}: {problem}");
                    if (done()) return;
                    Thread.Sleep(10);
                } while (timer.Elapsed < TimeSpan.FromSeconds(8));

                throw new TimeoutException($"{failure}. Menu connected: {bridge.Connected}.");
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
    }
}
