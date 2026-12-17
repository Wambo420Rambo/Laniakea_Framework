using System.Numerics;
using ImGuiNET;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.PixelFormats;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>A backend that only records what Laniakea UI asks of it.</summary>
internal sealed class FakeBackend : ILaniakeaBackend
{
    public readonly List<(int Width, int Height, byte FirstRed)> Created = [];
    public readonly List<IntPtr> Destroyed = [];
    public int FontRequests;
    public int Closes;

    public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height)
    {
        Assert.Equal(width * height * 4, rgba.Length);
        Created.Add((width, height, rgba[0]));
        return new IntPtr(1000 + Created.Count);
    }

    public void DestroyTexture(IntPtr texture) => Destroyed.Add(texture);

    public bool RebuildFonts(Action addFonts)
    {
        FontRequests++;
        return true; // fonts are left alone: other tests share ImGui's font state
    }

    public void Close() => Closes++;
}

public class PictureTests
{
    private static byte[] Png(int width, int height, Rgba32 colour)
    {
        using var image = new Image<Rgba32>(width, height, colour);
        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    private static byte[] Gif(params Rgba32[] frames)
    {
        using var image = new Image<Rgba32>(4, 3, frames[0]);
        image.Frames.RootFrame.Metadata.GetGifMetadata().FrameDelay = 5; // 50 ms
        foreach (var colour in frames.Skip(1))
        {
            using var frame = new Image<Rgba32>(4, 3, colour);
            frame.Frames.RootFrame.Metadata.GetGifMetadata().FrameDelay = 30; // 300 ms
            image.Frames.AddFrame(frame.Frames.RootFrame);
        }
        using var stream = new MemoryStream();
        image.SaveAsGif(stream);
        return stream.ToArray();
    }

    [Fact]
    public void A_png_is_read_as_rgba()
    {
        var picture = PictureDecoder.Read(Png(5, 2, new Rgba32(200, 10, 20, 255)));
        Assert.Equal((5, 2), (picture.Width, picture.Height));
        Assert.Equal(5 * 2 * 4, picture.Rgba.Length);
        Assert.Equal(200, picture.Rgba[0]);
        Assert.False(PictureDecoder.IsGif(Png(1, 1, default)));
    }

    [Fact]
    public void Junk_is_rejected() =>
        Assert.ThrowsAny<Exception>(() => PictureDecoder.Read("not a picture"u8.ToArray()));

    [Fact]
    public void An_animated_gif_uploads_each_frame_with_its_delay()
    {
        var bytes = Gif(new Rgba32(255, 0, 0, 255), new Rgba32(0, 255, 0, 255));
        Assert.True(PictureDecoder.IsGif(bytes));
        var backend = new FakeBackend();

        var frames = AnimatedFrames.Load(backend, bytes)!;

        Assert.Equal(2, frames.Count);
        Assert.Equal(new Vector2(4, 3), frames.Size);
        Assert.Equal([(4, 3, (byte)255), (4, 3, (byte)0)], backend.Created);
        Assert.Equal(frames.Handles[0], frames.At(10));   // first frame: 0–50 ms
        Assert.Equal(frames.Handles[1], frames.At(100));  // second: 50–350 ms
    }

    [Fact]
    public void A_still_gif_is_not_an_animation_and_frees_its_texture()
    {
        var backend = new FakeBackend();
        Assert.Null(AnimatedFrames.Load(backend, Gif(new Rgba32(1, 2, 3, 255))));
        Assert.Equal(backend.Created.Count, backend.Destroyed.Count);
    }
}

[Collection(TestCategories.WindowsDesktopCollection)] // one ImGui context per process
public sealed class AttachTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-attach-{Guid.NewGuid():N}");

    public AttachTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1280, 720);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Fonts.UseBuiltIn(); // Laniakea UI's fonts must belong to this context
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
    public void Runs_in_your_own_imgui_program_and_closes_through_the_backend()
    {
        var options = new LaniakeaOptions
        {
            Title = "attach-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        };
        var app = LaniakeaMenu.Create(new Sample(), options);
        var loaded = 0;
        app.Loaded += () => loaded++;
        var backend = new FakeBackend();

        var frame = app.Attach(backend);
        Assert.Equal(1, loaded);
        Assert.Equal(1, backend.FontRequests);
        Assert.Throws<InvalidOperationException>(() => app.Attach(backend));

        Frame(frame);
        app.Set(s => s.On = true);
        Frame(frame);
        Assert.True(app.Settings.On);

        app.Stop();
        Frame(frame);
        Assert.Equal(1, backend.Closes);
        Assert.True(app.Closed.IsCompleted);
        Assert.False(frame.IsRunning);
        Assert.Null(app.Error);

        Frame(frame); // does nothing once closed
        Assert.Equal(1, backend.Closes);
    }
    [Fact]
    public void Attached_dispose_requires_the_host_thread_and_does_not_need_another_frame()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "attach-dispose-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
        });
        var backend = new FakeBackend();
        var frame = app.Attach(backend);

        Exception? error = null;
        var worker = new Thread(() => error = Record.Exception(() => app.Dispose()))
        {
            IsBackground = true,
        };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(5)), "Disposal waited for a host frame that was never drawn.");
        Assert.IsType<InvalidOperationException>(error);
        Assert.True(frame.IsRunning);
        Assert.Equal(0, backend.Closes);

        // No subsequent frame is required once the owner thread disposes.
        app.Dispose();
        Assert.True(app.Closed.IsCompleted);
        Assert.False(frame.IsRunning);
        Assert.Equal(1, backend.Closes);
    }

}
