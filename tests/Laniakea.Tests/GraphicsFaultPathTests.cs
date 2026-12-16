using Laniakea.Overlay;

namespace Laniakea.Tests;

public sealed class GraphicsFaultPathTests
{
    [Fact]
    public void Denied_capture_pairs_a_button_released_outside_without_releasing_another_held_button()
    {
        var owner = IntPtr.Zero;
        var acquisitions = 0;
        var events = new List<(int, bool)>();
        void Send(int button, bool down) => events.Add((button, down));
        var input = new MouseCapture(123, () => owner, _ => acquisitions++, () => Assert.Fail("not our capture"));

        input.Button(0, true, Send);
        input.Button(1, true, Send);
        input.Reconcile(button => button == 1, Send); // left released outside our window
        input.Reconcile(button => button == 1, Send); // no duplicate release
        input.Button(0, false, Send); // a queued native up must not double-release
        input.Reconcile(_ => false, Send);

        Assert.Equal([(0, true), (1, true), (0, false), (1, false)], events);
        Assert.Equal(1, acquisitions);
        Assert.False(input.Active);
    }

    [Fact]
    public void Owned_capture_keeps_native_up_events_authoritative()
    {
        var window = (IntPtr)123;
        var owner = IntPtr.Zero;
        var events = new List<(int, bool)>();
        void Send(int button, bool down) => events.Add((button, down));
        var input = new MouseCapture(window, () => owner, handle => owner = handle, () => owner = IntPtr.Zero);

        input.Button(0, true, Send);
        input.Reconcile(_ => false, Send);
        Assert.True(input.Active);
        Assert.Equal([(0, true)], events);
        input.Button(0, false, Send);
        Assert.Equal([(0, true), (0, false)], events);
    }

    [Fact]
    public void Unknown_texture_does_not_draw_using_the_previous_texture()
    {
        var textures = new Dictionary<IntPtr, string> { [1] = "font", [2] = "image" };
        Assert.Equal(TextureSelection.Bind, TextureBinding.Select(textures, 1, 0, out var font));
        Assert.Equal("font", font);
        Assert.Equal(TextureSelection.Skip, TextureBinding.Select(textures, 99, 1, out _));
        Assert.Equal(TextureSelection.Skip, TextureBinding.Select(textures, 0, 0, out _));
        Assert.Equal(TextureSelection.Unchanged, TextureBinding.Select(textures, 1, 1, out _));
        Assert.Equal(TextureSelection.Bind, TextureBinding.Select(textures, 2, 1, out var image));
        Assert.Equal("image", image);
    }

    [Fact]
    public void A_failed_second_map_releases_only_the_successfully_mapped_buffer()
    {
        var events = new List<string>();
        var failure = new InvalidOperationException("index map failed");
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() =>
        {
            using var vertices = new GraphicsMap<string, int>("vertex", name => { events.Add("map " + name); return 1; },
                name => events.Add("unmap " + name));
            using var indices = new GraphicsMap<string, int>("index", name => { events.Add("map " + name); throw failure; },
                name => events.Add("unmap " + name));
        }));
        Assert.Equal(["map vertex", "map index", "unmap vertex"], events);
    }
}
