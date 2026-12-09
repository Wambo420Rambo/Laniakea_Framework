using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>
/// The headless harness: a real ImGui context, a fake backend and a real
/// <see cref="LaniakeaFrame"/>, driven for 600 frames with no window or GPU. The
/// desktop/GPU tests build on the same setup once the real overlay seam is ready.
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)]
[Trait(TestCategories.Name, TestCategories.Windows)]
[Trait(TestCategories.Name, TestCategories.Slow)]
public sealed class OverlayHarnessTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-harness-{Guid.NewGuid():N}");

    public OverlayHarnessTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1280, 720);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Fonts.UseBuiltIn();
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
    public void Six_hundred_menu_frames_finish_without_an_error()
    {
        var options = new LaniakeaOptions
        {
            Title = "harness-" + Guid.NewGuid().ToString("N"),
            AutoSave = false,
            ConfigsPage = false,
            ThemePage = false,
        };
        using var app = LaniakeaMenu.Create(new Sample(), options);
        var backend = new FakeBackend();
        var frame = app.Attach(backend);
        Assert.True(frame.IsRunning);

        for (var i = 0; i < 600; i++) Frame(frame);

        Assert.Null(app.Error);
        Assert.True(frame.IsRunning);

        app.Stop();
        Frame(frame);
        Assert.True(app.Closed.IsCompleted);
        Assert.Equal(1, backend.Closes);
    }
}
