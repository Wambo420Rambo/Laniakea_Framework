using System.IO.Pipes;
using Laniakea.Bridge;

namespace Laniakea.Tests;

public class BridgeGameTickTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(650)]
    public async Task A_game_whose_update_loop_pauses_sends_heartbeats_without_polling(int delayedReadMilliseconds)
    {
        var name = $"Paused-{Guid.NewGuid():N}";
        using var server = new NamedPipeServerStream(Wire.PipeName(name), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var link = LaniakeaLink.Connect(name);
        link.Heartbeat = TimeSpan.FromMilliseconds(100);
        var token = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(token).WaitAsync(TimeSpan.FromSeconds(10), token);
        using var reader = new StreamReader(server, leaveOpen: true);
        Assert.StartsWith("hello", await reader.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), token));
        using var writer = new StreamWriter(server, leaveOpen: true) { AutoFlush = true };
        await writer.WriteLineAsync(Wire.Line(Wire.Hello, Wire.Protocol.ToString()));
        await writer.WriteLineAsync(Wire.Line(Wire.Ready));

        // Do not call Poll at all. Check the real pipe traffic, not whether an
        // unusually short server deadline happened to survive machine load.
        if (delayedReadMilliseconds > 0) await Task.Delay(delayedReadMilliseconds, token);
        for (var i = 0; i < 3; i++)
            Assert.Equal(Wire.Beat, await reader.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), token));

        await writer.WriteLineAsync(Wire.Line(Wire.Set, "AfterPause", "true"));
        Assert.True(SpinWait.SpinUntil(() => link.Get("AfterPause", false), TimeSpan.FromSeconds(5)));
        Assert.True(link.Connected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Game_tick_does_not_run_an_entire_backlog_or_work_from_lost_menu(bool disconnect)
    {
        var name = $"GameTick-{Guid.NewGuid():N}";
        using var server = new NamedPipeServerStream(Wire.PipeName(name), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var link = LaniakeaLink.Connect(name);
        var token = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(token).WaitAsync(TimeSpan.FromSeconds(10), token);
        using var reader = new StreamReader(server, leaveOpen: true);
        Assert.StartsWith("hello", await reader.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), token));
        var writer = new StreamWriter(server, leaveOpen: true);
        var presses = 0;
        var lost = 0;
        using var handler = link.On("CenterPlayer", () => presses++);
        link.MenuLost += () => lost++;
        await writer.WriteLineAsync(Wire.Line(Wire.Hello, Wire.Protocol.ToString()));
        await writer.WriteLineAsync(Wire.Line(Wire.Ready));
        for (var i = 0; i < 2048; i++) await writer.WriteLineAsync(Wire.Line(Wire.Press, "CenterPlayer"));
        await writer.WriteLineAsync(Wire.Line(Wire.Set, "QueueMarker", "true"));
        await writer.FlushAsync(token);
        Assert.True(SpinWait.SpinUntil(() => link.Get("QueueMarker", false), TimeSpan.FromSeconds(5)));

        if (disconnect)
        {
            server.Dispose();
            Assert.True(SpinWait.SpinUntil(() => !link.Connected, TimeSpan.FromSeconds(5)));
            Assert.True(SpinWait.SpinUntil(() => { link.Poll(); return lost == 1; }, TimeSpan.FromSeconds(5)));
            Assert.Equal(0, presses);
        }
        else
        {
            for (var i = 0; i < 16 && presses == 0; i++) link.Poll();
            Assert.InRange(presses, 1, 256);
            for (var i = 0; i < 256 && presses < 2048; i++) link.Poll();
            Assert.Equal(2048, presses);
        }
    }

    [Fact]
    public async Task Game_tick_yields_after_a_slow_handler_without_preempting_it()
    {
        var name = $"SlowHandler-{Guid.NewGuid():N}";
        using var server = new NamedPipeServerStream(Wire.PipeName(name), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var link = LaniakeaLink.Connect(name);
        var token = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(token).WaitAsync(TimeSpan.FromSeconds(10), token);
        using var reader = new StreamReader(server, leaveOpen: true);
        Assert.StartsWith("hello", await reader.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), token));
        var writer = new StreamWriter(server, leaveOpen: true);
        var connected = false;
        link.MenuConnected += () => connected = true;
        await writer.WriteLineAsync(Wire.Line(Wire.Hello, Wire.Protocol.ToString()));
        await writer.WriteLineAsync(Wire.Line(Wire.Ready));
        await writer.FlushAsync(token);
        Assert.True(SpinWait.SpinUntil(() => { link.Poll(); return connected; }, TimeSpan.FromSeconds(5)));
        var calls = 0;
        using var handler = link.On("CenterPlayer", () =>
        {
            if (++calls != 1) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < 12) Thread.SpinWait(32);
        });
        await writer.WriteLineAsync(Wire.Line(Wire.Press, "CenterPlayer"));
        await writer.WriteLineAsync(Wire.Line(Wire.Press, "CenterPlayer"));
        await writer.WriteLineAsync(Wire.Line(Wire.Set, "QueueMarker", "true"));
        await writer.FlushAsync(token);
        Assert.True(SpinWait.SpinUntil(() => link.Get("QueueMarker", false), TimeSpan.FromSeconds(5)));
        for (var i = 0; i < 16 && calls == 0; i++) link.Poll();
        Assert.Equal(1, calls);
        link.Poll();
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task An_early_press_during_initial_settings_is_discarded_without_losing_the_menu()
    {
        var name = $"InitialSettings-{Guid.NewGuid():N}";
        using var server = new NamedPipeServerStream(Wire.PipeName(name), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var link = LaniakeaLink.Connect(name);
        var token = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(token).WaitAsync(TimeSpan.FromSeconds(10), token);
        using var reader = new StreamReader(server, leaveOpen: true);
        Assert.StartsWith("hello", await reader.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), token));
        var writer = new StreamWriter(server, leaveOpen: true);
        var sawStartupMarker = false;
        link.LogTraffic = true;
        link.Log += line => sawStartupMarker |= line.Contains("StartupMarker", StringComparison.Ordinal);
        var received = 0;
        using var handler = link.On("CenterPlayer", () => received++);
        await writer.WriteLineAsync(Wire.Line(Wire.Hello, Wire.Protocol.ToString()));
        await writer.WriteLineAsync(Wire.Line(Wire.Press, "CenterPlayer"));
        await writer.WriteLineAsync(Wire.Line(Wire.Set, "SpawnSpeed", "160"));
        await writer.WriteLineAsync(Wire.Line(Wire.Set, "StartupMarker", "true"));
        await writer.FlushAsync(token);
        Assert.True(SpinWait.SpinUntil(() => { link.Poll(); return sawStartupMarker; }, TimeSpan.FromSeconds(5)));
        Assert.False(link.Connected);
        Assert.Equal(0, link.Get("SpawnSpeed", 0));
        await writer.WriteLineAsync(Wire.Line(Wire.Ready));
        await writer.WriteLineAsync(Wire.Line(Wire.Press, "CenterPlayer"));
        await writer.WriteLineAsync(Wire.Line(Wire.Set, "QueueMarker", "true"));
        await writer.FlushAsync(token);
        Assert.True(SpinWait.SpinUntil(() => link.Get("QueueMarker", false), TimeSpan.FromSeconds(5)));
        Assert.True(link.Connected);
        Assert.Equal(160, link.Get("SpawnSpeed", 0));
        for (var i = 0; i < 16; i++) link.Poll();
        Assert.Equal(1, received);
    }

    [Fact]
    public async Task Disposing_a_registration_drops_a_press_that_has_not_run()
    {
        var name = $"Unsubscribe-{Guid.NewGuid():N}";
        using var server = new NamedPipeServerStream(Wire.PipeName(name), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var link = LaniakeaLink.Connect(name);
        var token = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(token).WaitAsync(TimeSpan.FromSeconds(10), token);
        using var reader = new StreamReader(server, leaveOpen: true);
        Assert.StartsWith("hello", await reader.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), token));
        using var writer = new StreamWriter(server, leaveOpen: true) { AutoFlush = true };
        var calls = 0;
        using var handler = link.On("Reset", () => calls++);
        await writer.WriteLineAsync(Wire.Line(Wire.Hello, Wire.Protocol.ToString()));
        await writer.WriteLineAsync(Wire.Line(Wire.Ready));
        await writer.WriteLineAsync(Wire.Line(Wire.Press, "Reset"));
        await writer.WriteLineAsync(Wire.Line(Wire.Set, "QueueMarker", "true"));
        Assert.True(SpinWait.SpinUntil(() => link.Get("QueueMarker", false), TimeSpan.FromSeconds(5)));

        handler.Dispose();
        for (var i = 0; i < 16; i++) link.Poll();

        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task A_send_started_in_one_session_never_reaches_its_replacement()
    {
        var name = $"Reconnect-{Guid.NewGuid():N}";
        NamedPipeServerStream NewServer() => new(Wire.PipeName(name), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

        var token = TestContext.Current.CancellationToken;
        using var first = NewServer();
        using var link = LaniakeaLink.Connect(name);
        async Task<StreamReader> StartMenu(NamedPipeServerStream server)
        {
            await server.WaitForConnectionAsync(token).WaitAsync(TimeSpan.FromSeconds(10), token);
            var reader = new StreamReader(server, leaveOpen: true);
            Assert.StartsWith("hello", await reader.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), token));
            using var writer = new StreamWriter(server, leaveOpen: true) { AutoFlush = true };
            await writer.WriteLineAsync(Wire.Line(Wire.Hello, Wire.Protocol.ToString()));
            await writer.WriteLineAsync(Wire.Line(Wire.Ready));
            Assert.True(SpinWait.SpinUntil(() => link.Connected, TimeSpan.FromSeconds(5)));
            return reader;
        }

        using var firstReader = await StartMenu(first);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sending = Task.Run(() => link.Set("OldValue", new DeferredText(() =>
        {
            started.SetResult();
            release.Task.WaitAsync(token).GetAwaiter().GetResult();
            return "160";
        })), token);
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
            first.Dispose();
            Assert.True(SpinWait.SpinUntil(() => !link.Connected, TimeSpan.FromSeconds(5)));
            using var second = NewServer();
            using var secondReader = await StartMenu(second);
            release.SetResult();
            await sending.WaitAsync(TimeSpan.FromSeconds(5), token);
            link.Set("CurrentValue", 10);

            string? line;
            do
            {
                line = await secondReader.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), token);
            } while (line == Wire.Beat);
            Assert.Equal(Wire.Line(Wire.Put, "CurrentValue", "10"), line);
        }
        finally
        {
            release.TrySetResult();
            await sending.WaitAsync(TimeSpan.FromSeconds(5), token);
        }
    }

    private sealed class DeferredText(Func<string> read)
    {
        public override string ToString() => read();
    }

    [Fact]
    public async Task Incomplete_startup_returns_to_waiting_for_a_menu()
    {
        var name = $"Startup-{Guid.NewGuid():N}";
        using var server = new NamedPipeServerStream(Wire.PipeName(name), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var link = LaniakeaLink.Connect(name);
        var token = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(token).WaitAsync(TimeSpan.FromSeconds(10), token);
        using var reader = new StreamReader(server, leaveOpen: true);
        Assert.StartsWith("hello", await reader.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), token));
        var writer = new StreamWriter(server, leaveOpen: true) { AutoFlush = true };
        await writer.WriteLineAsync(Wire.Line(Wire.Hello, Wire.Protocol.ToString()));
        // The menu starts normally but never finishes loading its settings.
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (link.Problem is null && timer.Elapsed < TimeSpan.FromSeconds(13))
            await Task.Delay(50, token);
        Assert.False(link.Connected);
        Assert.Contains("startup", link.Problem);
    }
}
