using Laniakea.Rendering;

namespace Laniakea.Tests;

public sealed class AnimatedFramesTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(99, 0)]
    [InlineData(100, 1)]
    [InlineData(250, 2)]
    [InlineData(300, 0)] // loops
    [InlineData(1_000_050, 1)]
    public void The_frame_shown_follows_the_gif_delays(long milliseconds, int frame) =>
        Assert.Equal(frame, AnimatedFrames.IndexAt([100, 200, 300], milliseconds));
}
