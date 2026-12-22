using Laniakea.Rendering;
using Laniakea.Shell;

namespace Laniakea.Tests;

public sealed class UnloadButtonTests
{
    [Fact]
    public void Exit_ignores_double_clicks_until_three_hundred_milliseconds_have_passed()
    {
        var button = new UnloadButton(new Skin(new Theme()), Key.None);
        Assert.False(button.Click(1000));
        Assert.True(button.Armed);
        Assert.False(button.Click(1001));
        Assert.False(button.Click(1299));
        Assert.True(button.Click(1300));
    }

    [Fact]
    public void Exit_confirmation_expires_after_three_seconds_and_disarm_resets_the_delay()
    {
        var button = new UnloadButton(new Skin(new Theme()), Key.None);
        Assert.False(button.Click(1000));
        Assert.False(button.Click(4001)); // expired: starts a new window
        Assert.False(button.Click(4300));
        Assert.True(button.Click(4301));
        button.Disarm();
        Assert.False(button.Armed);
        Assert.False(button.Click(4400));
        Assert.False(button.Click(4699));
        Assert.True(button.Click(4700));
    }
}
