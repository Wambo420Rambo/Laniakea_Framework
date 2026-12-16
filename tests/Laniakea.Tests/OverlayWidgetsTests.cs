using System.Numerics;
using ImGuiNET;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>Notifications and the watermark follow the Theme page's position, time and size.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class OverlayWidgetsTests : IDisposable
{
    private readonly LaniakeaContext _fontsContext = new();
    private readonly IntPtr _context;

    public OverlayWidgetsTests()
    {
        _fontsContext.MakeCurrent();
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Fonts.UseBuiltIn();
        Notifications.Clear();
    }

    public void Dispose()
    {
        Notifications.Corner = ScreenCorner.BottomRight;
        Notifications.Scale = 1f;
        Notifications.Seconds = 3.5f;
        Notifications.Clear();
        _fontsContext.ReleaseCurrent();
        ImGui.DestroyContext(_context);
    }

    // Bounds of everything drawn on the list by draw.
    private static unsafe (Vector2 Min, Vector2 Max) Bounds(Action<Painter> draw)
    {
        ImGui.NewFrame();
        var list = ImGui.GetForegroundDrawList();
        var from = list.VtxBuffer.Size;
        draw(new Painter(list));
        var min = new Vector2(float.MaxValue);
        var max = new Vector2(float.MinValue);
        var vertices = (ImDrawVert*)list.VtxBuffer.Data;
        for (var i = from; i < list.VtxBuffer.Size; i++)
        {
            min = Vector2.Min(min, vertices[i].pos);
            max = Vector2.Max(max, vertices[i].pos);
        }
        ImGui.Render();
        return (min, max);
    }

    [Fact]
    public void Notifications_go_to_the_chosen_corner_at_the_chosen_size()
    {
        Notifications.Show("Hello");
        Thread.Sleep(300); // past the slide-in

        Notifications.Corner = ScreenCorner.TopLeft;
        var normal = Bounds(p => Notifications.Draw(p, Themes.Dark, new Vector2(1920, 1080)));
        Assert.True(normal.Min.X < 30 && normal.Min.Y < 30, $"{normal}");

        Notifications.Scale = 2f;
        var big = Bounds(p => Notifications.Draw(p, Themes.Dark, new Vector2(1920, 1080)));
        Assert.Equal((normal.Max.X - normal.Min.X) * 2f, big.Max.X - big.Min.X, 0);

        Notifications.Corner = ScreenCorner.BottomRight;
        var corner = Bounds(p => Notifications.Draw(p, Themes.Dark, new Vector2(1920, 1080)));
        Assert.True(corner.Max.X > 1880 && corner.Max.Y > 1040, $"{corner}");
    }

    [Fact]
    public void Notifications_last_the_chosen_time()
    {
        Notifications.Seconds = 0.2f;
        Notifications.Show("Short");
        Thread.Sleep(350);
        Bounds(p => Notifications.Draw(p, Themes.Dark, new Vector2(1920, 1080)));
        Assert.Empty(Notifications.Current);
    }

    [Fact]
    public void The_watermark_grows_with_its_size()
    {
        var normal = Bounds(p => Watermark.Draw(p, Themes.Dark, "LANIAKEA"));
        var big = Bounds(p => Watermark.Draw(p, Themes.Dark, "LANIAKEA", 1.5f));
        Assert.Equal((normal.Max.Y - normal.Min.Y) * 1.5f, big.Max.Y - big.Min.Y, 0);
        Assert.True(Vector2.Distance(normal.Min, big.Min) < 1f, $"{normal.Min} {big.Min}"); // grows from its corner
    }
}
