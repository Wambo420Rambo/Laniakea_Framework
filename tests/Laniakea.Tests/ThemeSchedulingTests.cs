namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class ThemeSchedulingTests
{
    private sealed class Sample { [Toggle] public bool Enabled; }

    [Fact]
    public void A_later_assignment_is_not_lost_when_two_theme_changes_apply_in_reverse_order()
    {
        using var app = LaniakeaMenu.Create(new Sample(),
            new LaniakeaOptions { Title = "theme-scheduling-" + Guid.NewGuid().ToString("N") });
        var first = new Theme().WithAccent(Theme.Rgb(0xFF0000));
        var second = new Theme().WithAccent(Theme.Rgb(0x00FF00));
        var waiting = new Thread(() => app.Theme = first) { IsBackground = true };

        lock (app.Lifecycle.LateGate)
        {
            waiting.Start();
            // The first setter has entered the lifecycle path and is now waiting
            // for this lock. The test owns it and can apply the second change first.
            Assert.True(SpinWait.SpinUntil(() => (waiting.ThreadState & ThreadState.WaitSleepJoin) != 0,
                TimeSpan.FromSeconds(5)));
            app.Theme = second;
            Assert.Same(second, app.Theme);
        }

        Assert.True(waiting.Join(TimeSpan.FromSeconds(5)));
        Assert.Same(first, app.Theme);

        app.Theme = second;
        Assert.Same(second, app.Theme);
        Assert.Same(second, app.Setup.Skin.Theme);
    }
}
