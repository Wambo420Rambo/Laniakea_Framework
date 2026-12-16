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

    [Fact]
    public void An_edit_queued_during_a_failed_start_is_settled_before_new_edits()
    {
        using var app = LaniakeaMenu.Create(new FailingSettings(), new() { AutoSave = false, SingleInstance = false });
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var token = TestContext.Current.CancellationToken;
        FailingSettings.BeforeCopy = () =>
        {
            entered.Set();
            Assert.True(release.Wait(TimeSpan.FromSeconds(5), token));
            throw new InvalidOperationException("startup test failure");
        };
        Exception? error = null;
        var startup = new Thread(() => error = Record.Exception(app.Start)) { IsBackground = true };
        try
        {
            startup.Start();
            Assert.True(entered.Wait(TimeSpan.FromSeconds(5), token));
            app.Set(s => s.On, true);
            app.Stop();
            Assert.False(app.Settings.On);
        }
        finally
        {
            release.Set();
            Assert.True(startup.Join(TimeSpan.FromSeconds(5)));
            FailingSettings.BeforeCopy = null;
        }
        Assert.Contains("startup test failure", error?.ToString());
        Assert.False(app.IsRunning);
        Assert.True(app.Settings.On);
        app.Set(s => s.On, false);
        Assert.False(app.Settings.On);
        var backend = new FakeBackend();
        var frame = app.Attach(backend);
        Assert.Empty(app.Lifecycle.Posted); // No stale edit or stop can run on the next frame.
        Assert.True(frame.IsRunning);
        Assert.Equal(0, backend.Closes);
        Assert.False(app.Settings.On);
    }

    [Fact]
    public void Dispose_during_a_failed_start_can_close_the_abandoned_app()
    {
        var app = LaniakeaMenu.Create(new FailingSettings(), new() { AutoSave = false, SingleInstance = false });
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var token = TestContext.Current.CancellationToken;
        FailingSettings.BeforeCopy = () =>
        {
            entered.Set();
            Assert.True(release.Wait(TimeSpan.FromSeconds(5), token));
            throw new InvalidOperationException("startup test failure");
        };
        Exception? error = null;
        var startup = new Thread(() => error = Record.Exception(app.Start)) { IsBackground = true };
        var disposer = new Thread(app.Dispose) { IsBackground = true };
        try
        {
            startup.Start();
            Assert.True(entered.Wait(TimeSpan.FromSeconds(5), token));
            disposer.Start();
            Assert.True(SpinWait.SpinUntil(() => (disposer.ThreadState & ThreadState.WaitSleepJoin) != 0,
                TimeSpan.FromSeconds(5)));
        }
        finally
        {
            release.Set();
            Assert.True(startup.Join(TimeSpan.FromSeconds(5)));
            FailingSettings.BeforeCopy = null;
        }

        Assert.Contains("startup test failure", error?.ToString());
        var completed = disposer.Join(TimeSpan.FromSeconds(1));
        if (!completed) // Unblock a broken implementation before failing the test.
        {
            app.Dispose();
            Assert.True(disposer.Join(TimeSpan.FromSeconds(5)));
        }
        Assert.True(completed);
        Assert.True(app.Closed.IsCompletedSuccessfully);
    }

    public sealed class FailingSettings
    {
        internal static Action? BeforeCopy;
        public FailingSettings() => BeforeCopy?.Invoke();
        [Toggle] public bool On;
    }

    private sealed class Settings
    {
        [Toggle] public bool On;
    }
}
