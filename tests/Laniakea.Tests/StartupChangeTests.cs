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
    public void An_inline_settings_edit_cannot_reenter_startup_on_its_own_thread()
    {
        using var app = LaniakeaMenu.Create(new Settings(), new() { AutoSave = false, SingleInstance = false });
        var backend = new FakeBackend();
        app.Set(s =>
        {
            var error = Assert.Throws<InvalidOperationException>(() => app.Attach(backend));
            Assert.Contains("settings operation", error.Message);
            Assert.False(app.IsRunning);
            s.On = true;
        });

        Assert.True(app.Attach(backend).IsRunning);
        Assert.True(app.Settings.On);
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

    [Fact]
    public void Failed_start_with_existing_settings_replays_once_in_app_context_and_retains_edit_on_retry()
    {
        var path = Path.Combine(Path.GetTempPath(), $"laniakea-startup-{Guid.NewGuid():N}.json");
        const string original = """{"version":1,"settings":{"On":false}}""";
        File.WriteAllText(path, original);
        try
        {
            using var app = LaniakeaMenu.Create(new FailingSettings(), new() { AutoSave = true, SettingsFile = path, SingleInstance = false });
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            var token = TestContext.Current.CancellationToken;
            FailingSettings.BeforeCopy = () =>
            {
                entered.Set();
                Assert.True(release.Wait(TimeSpan.FromSeconds(5), token));
                throw new InvalidOperationException("startup test failure after load");
            };
            var contexts = new List<LaniakeaContext>();
            Exception? error = null;
            var startup = new Thread(() => error = Record.Exception(app.Start)) { IsBackground = true };
            try
            {
                startup.Start();
                Assert.True(entered.Wait(TimeSpan.FromSeconds(5), token));
                app.Set(s =>
                {
                    contexts.Add(LaniakeaContext.Current);
                    s.On = true;
                });
            }
            finally
            {
                release.Set();
                Assert.True(startup.Join(TimeSpan.FromSeconds(5)));
                FailingSettings.BeforeCopy = null;
            }

            Assert.Contains("startup test failure after load", error?.ToString());
            Assert.True(app.Settings.On);
            Assert.Equal(original, File.ReadAllText(path));

            var frame = app.Attach(new FakeBackend());
            Assert.True(frame.IsRunning);
            Assert.True(app.Settings.On);
            Assert.Same(app.Setup.Context, Assert.Single(contexts));
            Assert.Empty(app.Lifecycle.Posted);
            app.Dispose();
            Assert.True(System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!["settings"]!["On"]!.GetValue<bool>());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Failed_start_with_existing_settings_defers_edits_until_initial_load_succeeds(bool retry)
    {
        var path = Path.Combine(Path.GetTempPath(), $"laniakea-startup-{Guid.NewGuid():N}.json");
        const string original = """{"version":1,"settings":{"FromFile":true,"On":false}}""";
        File.WriteAllText(path, original);
        try
        {
            using var app = LaniakeaMenu.Create(new FailingLoadSettings(),
                new() { AutoSave = true, SettingsFile = path, SingleInstance = false });
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            var token = TestContext.Current.CancellationToken;
            app.Settings.BeforeLoad = () =>
            {
                entered.Set();
                Assert.True(release.Wait(TimeSpan.FromSeconds(5), token));
                throw new InvalidOperationException("startup test failure during load");
            };
            var sequence = new List<int>();
            Exception? error = null;
            var startup = new Thread(() => error = Record.Exception(app.Start)) { IsBackground = true };
            try
            {
                startup.Start();
                Assert.True(entered.Wait(TimeSpan.FromSeconds(5), token));
                app.Set(s => { sequence.Add(1); s.On = true; });
            }
            finally
            {
                release.Set();
                Assert.True(startup.Join(TimeSpan.FromSeconds(5)));
                app.Settings.BeforeLoad = null;
            }

            Assert.Contains("startup test failure during load", error?.ToString());
            app.Set(s => { sequence.Add(2); s.On = false; });
            Assert.Empty(sequence);
            Assert.Equal(original, File.ReadAllText(path));
            if (!retry)
            {
                app.Dispose();
                app.Set(s => s.On = true);
                Assert.Empty(sequence);
                Assert.Equal(original, File.ReadAllText(path));
                return;
            }

            var frame = app.Attach(new FakeBackend());
            Assert.True(frame.IsRunning);
            Assert.True(app.Settings.FromFile);
            // Use the ordinary close drain rather than starting any rendered frame.
            app.Dispose();
            Assert.Equal([1, 2], sequence);
            var saved = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!["settings"]!;
            Assert.True(saved["FromFile"]!.GetValue<bool>());
            Assert.False(saved["On"]!.GetValue<bool>());
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class FailingLoadSettings
    {
        public Action? BeforeLoad;
        private bool _fromFile;

        [Toggle]
        public bool FromFile
        {
            get => _fromFile;
            set
            {
                BeforeLoad?.Invoke();
                _fromFile = value;
            }
        }

        [Toggle] public bool On;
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
