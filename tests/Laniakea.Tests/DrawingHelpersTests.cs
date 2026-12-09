using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Tests;

public class DrawingHelpersTests
{
    [Fact]
    public void FromPoints_takes_corners_in_any_order()
    {
        Assert.Equal(new Rect(10, 20, 30, 40), Rect.FromPoints(new Vector2(40, 60), new Vector2(10, 20)));
        Assert.Equal(new Rect(10, 20, 30, 40), Rect.FromPoints(new Vector2(10, 60), new Vector2(40, 20)));
    }

    [Fact]
    public void Shared_hands_over_the_latest_object()
    {
        var shared = new Shared<string>("start");
        Assert.Equal("start", shared.Latest);
        shared.Publish("next");
        Assert.Equal("next", shared.Latest);
        Assert.True(shared.Age < TimeSpan.FromSeconds(5));
        Assert.Throws<ArgumentNullException>(() => shared.Publish(null!));
    }

    [Fact]
    public void Shared_is_never_torn_across_threads()
    {
        var shared = new Shared<int[]>([0, 0]);
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        var writer = Task.Run(() =>
        {
            for (var i = 1; !stop.IsCancellationRequested; i++) shared.Publish([i, i]);
        }, TestContext.Current.CancellationToken);
        while (!writer.IsCompleted)
        {
            var pair = shared.Latest;
            Assert.Equal(pair[0], pair[1]);
        }
    }
}
