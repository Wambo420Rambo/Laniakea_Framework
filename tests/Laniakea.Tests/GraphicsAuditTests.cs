using Laniakea.Host;
using Laniakea.Model;
using Laniakea.Overlay;

namespace Laniakea.Tests;

public sealed class GraphicsAuditTests
{
    [Theory]
    [InlineData(4, 1, 1, true)]
    [InlineData(15, 2, 2, false)]
    [InlineData(0, 32768, 32768, false)]
    [InlineData(0, int.MaxValue, int.MaxValue, false)]
    [InlineData(4, 0, 1, false)]
    public void Native_texture_upload_checks_pixel_count_without_integer_overflow(int bytes, int width, int height, bool valid)
        => Assert.Equal(valid, Dx11Renderer.HasCompletePixels(bytes, width, height));

    private sealed class Resource(string name, List<string> released, bool throws = false) : IDisposable
    {
        public void Dispose()
        {
            released.Add(name);
            if (throws) throw new InvalidOperationException("simulated cleanup failure");
        }
    }

    [Fact]
    public void Failed_device_construction_releases_partial_resources_in_reverse_order()
    {
        var released = new List<string>();
        var failure = Assert.Throws<InvalidOperationException>((Action)(() =>
        {
            using var construction = new DeviceConstruction();
            construction.Own(new Resource("device", released));
            construction.Own(new Resource("context", released, throws: true));
            construction.Own(new Resource("swap chain", released));
            throw new InvalidOperationException("simulated render target failure");
        }));
        Assert.Equal("simulated render target failure", failure.Message);
        Assert.Equal(["swap chain", "context", "device"], released);

        released.Clear();
        using (var construction = new DeviceConstruction())
        {
            construction.Own(new Resource("transferred", released));
            construction.Complete();
        }
        Assert.Empty(released);
    }

    [Fact]
    public void A_consumed_tap_is_shared_by_all_frame_readers_and_resampled_next_frame()
    {
        var context = new LaniakeaContext();
        var reads = 0;
        context.IsKeyDown = key => key == Key.F8 && ++reads == 1;
        context.BeginKeyFrame();
        Assert.True(context.FrameKeyDown(Key.F8));
        Assert.True(context.FrameKeyDown(Key.F8));
        Assert.Equal(1, reads);
        context.BeginKeyFrame();
        Assert.False(context.FrameKeyDown(Key.F8));
        Assert.Equal(2, reads);
    }

    public sealed class Item
    {
        public int Reads;
        private string _name = "Berlin";
        [Text] public string Name { get { Reads++; return _name; } set => _name = value; }
        [Toggle] public bool Available;
        [Toggle] public bool Open;
    }

    public sealed class Settings
    {
        [ListOf(typeof(Item))] public List<Item> Cities = [new()];
    }

    [Fact]
    public void Query_rescoring_reads_each_live_list_title_once()
    {
        var settings = new Settings();
        var index = new SearchIndex(MenuModel.Build(settings), new LaniakeaContext());
        Assert.NotEmpty(index.Find("Berlin"));
        settings.Cities[0].Reads = 0;
        Assert.NotEmpty(index.Find("Berl"));
        Assert.Equal(1, settings.Cities[0].Reads);
        settings.Cities[0].Name = "Hamburg";
        Assert.Empty(index.Find("Berl"));
        Assert.NotEmpty(index.Find("Hamburg"));
    }
}
