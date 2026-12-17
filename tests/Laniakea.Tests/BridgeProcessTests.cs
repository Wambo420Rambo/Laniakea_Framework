using System.Diagnostics;
using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

// A real second process running the game-side Laniakea.Bridge, not just a link in this process.
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class BridgeProcessTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-process-{Guid.NewGuid():N}");

    public BridgeProcessTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Fonts.UseBuiltIn();
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    [Fact]
    public void A_real_process_connects_over_the_pipe_and_its_callbacks_run()
    {
        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        var dll = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            $"../../../../../samples/Laniakea.Bridge.Sample/bin/{configuration}/net10.0/Laniakea.Bridge.Sample.dll"));
        if (!File.Exists(dll)) Assert.Skip("Build samples/Laniakea.Bridge.Sample first.");

        using var process = Process.Start(new ProcessStartInfo("dotnet", $"\"{dll}\"")
        {
            WorkingDirectory = Path.GetDirectoryName(dll)!,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        })!;

        var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "process-" + Guid.NewGuid().ToString("N"),
            ConfigsPage = false,
            ThemePage = false,
            StartHidden = true,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        });
        try
        {
            var bridge = app.OpenBridge("Sample"); // the name Laniakea.Bridge.Sample connects with
            var frame = app.Attach(new FakeBackend());
            Fonts.UseBuiltIn();
            var cancellation = TestContext.Current.CancellationToken;
            var firstLine = process.StandardOutput.ReadLineAsync(cancellation);

            var deadline = Environment.TickCount64 + 8000;
            while (!bridge.Connected && Environment.TickCount64 < deadline)
            {
                Frame(frame);
                Thread.Sleep(10);
            }

            Assert.True(bridge.Connected, "The second process never connected to the bridge.");
#pragma warning disable xUnit1031, xUnit1051 // this test stays on the render thread so Attach's Dispose doesn't wait for a frame
            Assert.True(firstLine.AsTask().Wait(5000), "The process never printed its start line.");
            Assert.StartsWith("Waiting for the menu", firstLine.Result);
            var connected = process.StandardOutput.ReadLineAsync(cancellation).AsTask();
            Assert.True(connected.Wait(5000), "The process never printed its MenuConnected line.");
            Assert.Equal("Menu connected.", connected.Result);
#pragma warning restore xUnit1031, xUnit1051
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            app.Dispose();
        }
    }
}
