using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>
/// A menu drawn smaller than 100 % (a 720p screen) is laid out at 100 %, so its
/// layout reaches past the screen's right and bottom edge although the scaled
/// menu fits. Those parts must still draw and take clicks.
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class ScaledLayoutTests : IDisposable
{
    private readonly IntPtr _context;

    public ScaledLayoutTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1280, 720);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
    }

    public void Dispose() => ImGui.DestroyContext(_context);

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    [Fact]
    public void At_720p_the_close_button_at_the_far_right_edge_still_takes_a_click()
    {
        using var app = LaniakeaMenu.Create(new global::Settings(), new LaniakeaOptions
        {
            Title = "scaled-" + Guid.NewGuid().ToString("N"),
            Theme = SampleTheme.Value,
            AutoSave = false,
            ErrorDialog = ErrorDialog.Never,
        });
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Frame(frame);

        var menu = app.Runtime!.Menu;
        var bounds = menu.ScreenBounds;
        Assert.True(menu.Scale < 0.7f, $"The menu should be scaled down at 720p, not {menu.Scale}.");
        // The 100 % layout's right edge is past the screen: this is the case that was clipped.
        Assert.True(bounds.X + bounds.W / menu.Scale > 1280f, "The test's layout no longer reaches past the screen.");

        // The close button: 26 × 28 layout pixels in from the window's top-right corner.
        var close = new Vector2(bounds.Right - 26f * menu.Scale, bounds.Y + 28f * menu.Scale);
        var io = ImGui.GetIO();
        io.AddMousePosEvent(close.X, close.Y);
        Frame(frame);
        io.AddMouseButtonEvent(0, true);
        Frame(frame);
        io.AddMouseButtonEvent(0, false);
        Frame(frame);
        Frame(frame);

        Assert.False(app.Visible, "A click on the close button at the menu's right edge did nothing: that part of the window is still clipped.");
    }
}
