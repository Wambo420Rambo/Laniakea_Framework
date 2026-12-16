using Laniakea.Host;

namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class StartupChangeTests
{
    [Fact]
    public void Start_waits_for_a_prestart_change_that_already_owns_the_settings()
    {
        var life = new AppLifecycle(new object(), "startup-" + Guid.NewGuid(), singleInstance: false);
        using var attempted = new ManualResetEventSlim();
        using var started = new ManualResetEventSlim();
        Exception? failure = null;
        var worker = new Thread(() =>
        {
            attempted.Set();
            try { life.Begin(); }
            catch (Exception ex) { failure = ex; }
            finally { started.Set(); }
        }) { IsBackground = true };

        bool beganWhileLocked;
        lock (life.LateGate)
        {
            worker.Start();
            Assert.True(attempted.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            beganWhileLocked = started.Wait(TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken);
        }

        Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
        try
        {
            Assert.Null(failure);
            Assert.False(beganWhileLocked);
            Assert.True(life.IsRunning);
        }
        finally
        {
            if (life.IsRunning) life.Close();
        }
    }

    [Fact]
    public void Set_rechecks_the_running_state_after_waiting_for_a_prestart_change()
    {
        using var app = LaniakeaMenu.Create(new Settings(), new() { AutoSave = false, SingleInstance = false });
        var life = app.Lifecycle;
        using var attempted = new ManualResetEventSlim();
        var setter = new Thread(() =>
        {
            attempted.Set();
            app.Set(s => s.On, true);
        }) { IsBackground = true };

        try
        {
            lock (life.LateGate)
            {
                setter.Start();
                Assert.True(attempted.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
                Assert.True(SpinWait.SpinUntil(
                    () => (setter.ThreadState & ThreadState.WaitSleepJoin) != 0,
                    TimeSpan.FromSeconds(5)));
                life.Begin();
            }

            Assert.True(setter.Join(TimeSpan.FromSeconds(5)));
            Assert.False(app.Settings.On);
            life.Drain(ex => throw ex);
            Assert.True(app.Settings.On);
        }
        finally
        {
            if (life.IsRunning) life.Close();
        }
    }

    private sealed class Settings
    {
        [Toggle] public bool On;
    }
}
