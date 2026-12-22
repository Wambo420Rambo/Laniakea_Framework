using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Numerics;
using System.Text;
using ImGuiNET;
using Laniakea.Bridge;
using Laniakea.Tests.Shared;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>
/// The bridge's transport under stress: UTF-8 split across reads, lines that
/// never end, a full queue, and a protocol mismatch seen from the game side.
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class BridgeRobustnessTests : IDisposable
{
    public sealed class Settings
    {
        [Slider(0, 1000)] public float Fov = 90;
        [Toggle] public bool Immortal = true;
        [Text(MaxLength = 2_000_000)] public string Notes = "";
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-bridge-r-{Guid.NewGuid():N}");
    private readonly string _name = "robust-" + Guid.NewGuid().ToString("N")[..12];
    private readonly List<IDisposable> _cleanup = [];

    public BridgeRobustnessTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        foreach (var item in Enumerable.Reverse(_cleanup)) item.Dispose();
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    // ---- LineFramer -------------------------------------------------------

    [Fact]
    public void A_character_split_across_two_reads_stays_whole()
    {
        var bytes = Encoding.UTF8.GetBytes("pub\tTemp\t21 °C ä 😀\n");
        for (var cut = 1; cut < bytes.Length; cut++)
        {
            var framer = new LineFramer();
            framer.Append(bytes[..cut], cut);
            framer.Append(bytes[cut..], bytes.Length - cut);
            Assert.True(framer.TryTake(out var line));
            Assert.Equal("pub\tTemp\t21 °C ä 😀", line);
            Assert.False(framer.TryTake(out _));
        }
    }

    [Fact]
    public void Several_lines_in_one_read_and_crlf_come_out_one_by_one()
    {
        var framer = new LineFramer();
        var bytes = Encoding.UTF8.GetBytes("a\r\nbb\n\nccc");
        framer.Append(bytes, bytes.Length);
        Assert.True(framer.TryTake(out var first));
        Assert.True(framer.TryTake(out var second));
        Assert.True(framer.TryTake(out var third));
        Assert.False(framer.TryTake(out _));
        Assert.Equal(["a", "bb", ""], [first, second, third]);
        framer.Append([(byte)'\n'], 1);
        Assert.True(framer.TryTake(out var last));
        Assert.Equal("ccc", last);
    }

    [Fact]
    public void A_line_past_the_limit_throws_instead_of_growing()
    {
        var framer = new LineFramer(maxLineBytes: 100);
        var chunk = new byte[60];
        Array.Fill(chunk, (byte)'x');
        framer.Append(chunk, chunk.Length);
        Assert.False(framer.TryTake(out _));
        Assert.Throws<InvalidDataException>(() => framer.Append(chunk, chunk.Length));
    }

    // ---- Menu side --------------------------------------------------------

    [Fact]
    public void Non_ascii_text_published_in_pieces_arrives_intact()
    {
        var (_, frame, bridge) = Menu();
        using var pipe = RawGame();
        var text = new string('a', 4095) + "ä°😀";
        var bytes = Encoding.UTF8.GetBytes(Wire.Line(Wire.Publish, "Label", text) + "\n");
        var cut = Array.IndexOf(bytes, (byte)0xC3) + 1; // inside "ä"
        pipe.Write(bytes, 0, cut);
        pipe.Flush();
        Thread.Sleep(100);
        pipe.Write(bytes, cut, bytes.Length - cut);
        pipe.Flush();
        Until(() => bridge.Value("Label") is not null, frame);
        Assert.Equal(text, bridge.Value("Label"));
    }

    [Fact]
    public void A_line_that_never_ends_drops_the_game_with_a_log_line()
    {
        var (app, frame, bridge) = Menu();
        using var pipe = RawGame();
        Until(() => bridge.Connected, frame);
        var junk = new byte[64 * 1024];
        Array.Fill(junk, (byte)'x');
        try
        {
            for (var i = 0; i < 20; i++) pipe.Write(junk, 0, junk.Length); // 1.25 MB, no line break
        }
        catch (IOException)
        {
            // The menu already hung up.
        }

        Until(() => !bridge.Connected, frame);
        Assert.Contains(app.Log.Entries, line => line.Text.Contains("longer than"));
    }

    // queueSize 2 holds fewer lines than there are settings: the resync goes out in parts.
    [Theory]
    [InlineData(8)]
    [InlineData(2)]
    public async Task A_game_that_stops_reading_gets_every_setting_again_when_it_reads(int queueSize)
    {
        var (app, frame, bridge) = Menu(queueSize: queueSize);
        using var pipe = RawGame();
        Until(() => bridge.Connected, frame);

        // The game reads nothing: the pipe's buffer and then the queue fill up. A waiting
        // Set for one setting is replaced by the next, so each frame sends one big line.
        var flooded = Environment.TickCount64 + 30_000;
        for (var i = 0; !app.Log.Entries.Any(line => line.Text.Contains("stopped reading")); i++)
        {
            Assert.True(Environment.TickCount64 < flooded, "The queue never filled.");
            app.Set(s => s.Notes, new string((char)('a' + i % 26), 200_000));
            Frame(frame);
        }

        app.Set(s => s.Fov, 999f);
        Frame(frame);

        // Now it reads: the last value must arrive, even though its own line was dropped.
        var reader = new StreamReader(pipe, new UTF8Encoding(false));
        string? fov = null;
        var deadline = Environment.TickCount64 + 10_000;
        bool ResyncDone() => app.Log.Entries.Any(line => line.Text.Contains("settings sent again"));
        // Keep reading until the whole resync went out, not only until Fov: the
        // Windows pipe has no buffer, so the later parts only drain while we read.
        while ((fov != "999" || !ResyncDone()) && Environment.TickCount64 < deadline)
        {
            var reading = reader.ReadLineAsync(TestContext.Current.CancellationToken).AsTask();
            while (!reading.IsCompleted && Environment.TickCount64 < deadline && !(fov == "999" && ResyncDone()))
            {
                Frame(frame);
                Thread.Sleep(1);
            }

            if (!reading.IsCompleted) break;
            var fields = Wire.Split(await reading ?? "");
            if (fields.At(0) == Wire.Set && fields.At(1) == "Fov") fov = fields.At(2);
        }

        Assert.Equal("999", fov);
        Assert.True(ResyncDone(), "the resync didn't finish while the game read");
    }

    // The game side doesn't send a line the menu would refuse.
    [Fact]
    public void A_value_the_game_publishes_over_the_line_limit_is_not_sent_and_the_link_stays()
    {
        var (_, frame, bridge) = Menu();
        var link = LaniakeaLink.Connect(_name);
        _cleanup.Add(link);
        var logged = new List<string>();
        link.Log += logged.Add;
        UntilLink(() => link.Connected, frame, link);

        link.Publish("Dump", new string('x', LineFramer.MaxLineBytes + 10));
        link.Note(new string('y', LineFramer.MaxLineBytes + 10));
        link.Publish("Enemies", 3);
        UntilLink(() => bridge.Value("Enemies", 0) == 3, frame, link);

        Assert.True(link.Connected);
        Assert.Null(bridge.Value("Dump"));
        Assert.Contains(logged, line => line.Contains("Publish(\"Dump\")") && line.Contains("line limit"));
        Assert.Contains(logged, line => line.StartsWith("Note:") && line.Contains("line limit"));
    }

    // A game that switches between two problems is reported once per problem.
    [Fact]
    public void Each_bridge_problem_is_reported_once_until_a_game_connects()
    {
        var (app, frame, bridge) = Menu();
        for (var i = 0; i < 5; i++)
        {
            bridge.Failed("never said hello");
            bridge.Failed("first line was broken");
        }

        Frame(frame);
        Assert.Equal(2, app.Log.Entries.Count(line => line.Level == LogLevel.Error));
    }

    // A setting too long for one line is not sent, so the game doesn't loop on reconnects.
    [Fact]
    public void A_setting_over_the_line_limit_is_not_sent_and_the_game_stays_connected()
    {
        var (app, frame, bridge) = Menu();
        var link = LaniakeaLink.Connect(_name);
        _cleanup.Add(link);
        UntilLink(() => link.Connected, frame, link);

        app.Set(s => s.Notes, new string('x', LineFramer.MaxLineBytes + 10));
        app.Set(s => s.Fov, 321f);
        UntilLink(() => link.Get("Fov", 0f) == 321f, frame, link);

        Assert.True(link.Connected);
        Assert.Equal("", link.Get("Notes", "?"));
        Assert.True(bridge.SyncIncomplete);
        Assert.Equal("Incomplete", bridge.Status);
        Assert.Contains("incomplete", link.Problem!);
        Assert.Contains(app.Log.Entries, entry => entry.Text.Contains("\"Notes\"") && entry.Text.Contains("line limit"));
    }

    // A program that lies about its process id is refused and
    // leaves no send thread or queue behind.
    [Fact]
    public void A_refused_program_leaves_no_thread_behind()
    {
        var (app, frame, bridge) = Menu();
        bridge.ProcessOf = _ => 4242;   // the real id, as Windows would report it; the hello below says 1234
        var threads = System.Diagnostics.Process.GetCurrentProcess().Threads.Count;

        for (var i = 0; i < 20; i++)
        {
            using var pipe = new NamedPipeClientStream(".", Wire.PipeName(_name), PipeDirection.InOut, PipeOptions.Asynchronous);
            pipe.Connect(5000);
            var hello = Encoding.UTF8.GetBytes(Wire.Line(Wire.Hello, "3", "1234") + "\n");
            try
            {
                pipe.Write(hello, 0, hello.Length);
                pipe.Flush();
                new StreamReader(pipe, new UTF8Encoding(false)).ReadToEnd();   // the error line, then the menu hangs up
            }
            catch (IOException)
            {
                // A reset instead of a clean close on some platforms.
            }
        }

        Until(() => app.Log.Entries.Any(line => line.Text.Contains("is process 4242, so it was refused")), frame); // logged once
        Thread.Sleep(200);

        Assert.False(bridge.Connected);
        // 20 refusals used to leave 20 send threads; allow a little noise from the runtime.
        Assert.True(System.Diagnostics.Process.GetCurrentProcess().Threads.Count - threads < 10, "send threads were left behind");
    }

    // An error the read loop doesn't expect drops that one
    // connection; the bridge keeps listening, so the game reconnects without a menu restart.
    [Fact]
    public void An_unexpected_error_on_one_connection_does_not_stop_the_bridge()
    {
        var (app, frame, bridge) = Menu();
        var calls = 0;
        bridge.ProcessOf = _ => Interlocked.Increment(ref calls) == 1 ? throw new InvalidOperationException("broken client") : 0;

        var link = LaniakeaLink.Connect(_name);
        _cleanup.Add(link);
        UntilLink(() => link.Connected, frame, link);

        Assert.True(calls >= 2);
        Assert.Contains(app.Log.Entries, entry => entry.Text.Contains("broken client"));
        Assert.DoesNotContain(app.Log.Entries, entry => entry.Text.Contains("\" stopped:"));
    }

    // ---- Game side --------------------------------------------------------

    [Theory]
    [InlineData("2")]
    [InlineData("99")]
    public async Task The_game_side_refuses_a_menu_with_another_protocol(string offered)
    {
        using var server = TestMenuPipe.Open(Wire.PipeName(_name));
        var link = LaniakeaLink.Connect(_name);
        _cleanup.Add(link);
        var logged = new List<string>();
        link.Log += logged.Add;
        var cancellation = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);

        var reader = new StreamReader(server, new UTF8Encoding(false));
        var writer = new StreamWriter(server, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
        Assert.StartsWith("hello\t" + Wire.Protocol + "\t", await reader.ReadLineAsync(cancellation));
        // The refusal comes on hello; no "ready" after it. On Windows the link has
        // already hung up then, and writing it would throw "Pipe is broken".
        await writer.WriteLineAsync(Wire.Line(Wire.Hello, offered));

        // The link hangs up instead of turning the features on.
        try
        {
            await reader.ReadToEndAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);
        }
        catch (IOException)
        {
            // Hung up (a reset on some platforms): that is the point.
        }

        link.Poll();
        Assert.False(link.Connected);
        Assert.Equal("The game plugin and menu don't match. Install both from the same mod release.", link.Problem);
        Assert.Contains(logged, line => line.Contains($"menu protocol {offered}, game plugin speaks protocols {Wire.MinProtocol} to {Wire.Protocol}"));
    }

    [Fact]
    public async Task A_pipe_that_refuses_access_is_reported_once_with_the_reason()
    {
        TestCategories.RequireWindows();
        var security = new PipeSecurity();
        using (var me = WindowsIdentity.GetCurrent())
        {
            security.AddAccessRule(new PipeAccessRule(me.User!, PipeAccessRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new PipeAccessRule(me.User!, PipeAccessRights.ReadWrite, AccessControlType.Deny));
        }

        using var server = NamedPipeServerStreamAcl.Create(Wire.PipeName(_name), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, security);
        var link = LaniakeaLink.Connect(_name);
        _cleanup.Add(link);
        var logged = new List<string>();
        link.Log += logged.Add;
        var cancellation = TestContext.Current.CancellationToken;

        // Three reconnect attempts: the reason is said on the first, not again.
        var deadline = Environment.TickCount64 + 3_500;
        while (Environment.TickCount64 < deadline)
        {
            link.Poll();
            await Task.Delay(20, cancellation);
        }

        Assert.Single(logged, line => line.Contains("Windows refused access"));
        Assert.Contains("administrator", link.Problem);
        Assert.False(link.Connected);
    }

    [Fact]
    public async Task Dispose_ends_a_connected_link_without_waiting_for_the_menu()
    {
        using var server = TestMenuPipe.Open(Wire.PipeName(_name));
        var link = LaniakeaLink.Connect(_name);
        var cancellation = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);
        var reader = new StreamReader(server, new UTF8Encoding(false));
        Assert.StartsWith("hello\t" + Wire.Protocol + "\t", await reader.ReadLineAsync(cancellation));
        await server.WriteAsync(Encoding.UTF8.GetBytes("hello\t3\nready\n"), cancellation);
        var deadline = Environment.TickCount64 + 10_000;
        while (!link.Connected && Environment.TickCount64 < deadline) await Task.Delay(10, cancellation);
        Assert.True(link.Connected);

        // The menu says nothing more: the link's read is waiting. Dispose must end it, not time out.
        var watch = System.Diagnostics.Stopwatch.StartNew();
        link.Dispose();
        Assert.True(watch.ElapsedMilliseconds < 1_000, $"Dispose took {watch.ElapsedMilliseconds} ms.");
    }

    [Fact]
    public async Task The_game_side_says_why_it_dropped_an_oversized_line()
    {
        using var server = TestMenuPipe.Open(Wire.PipeName(_name));
        var link = LaniakeaLink.Connect(_name);
        _cleanup.Add(link);
        var logged = new List<string>();
        link.Log += logged.Add;
        var cancellation = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);

        var reader = new StreamReader(server, new UTF8Encoding(false));
        Assert.StartsWith("hello\t" + Wire.Protocol + "\t", await reader.ReadLineAsync(cancellation));
        var junk = Encoding.UTF8.GetBytes("hello\t3\nset\tBig\t" + new string('x', LineFramer.MaxLineBytes + 10));
        try
        {
            await server.WriteAsync(junk, cancellation);
        }
        catch (IOException)
        {
            // The link hung up mid-write.
        }

        var deadline = Environment.TickCount64 + 10_000;
        while (!logged.Any(line => line.Contains("can't take")) && Environment.TickCount64 < deadline)
        {
            link.Poll();
            await Task.Delay(10, cancellation);
        }

        Assert.Contains(logged, line => line.Contains("can't take"));
        Assert.False(link.Connected);
    }

    // F2: the connect burst (hello, every setting, ready) doesn't fit in the queue of
    // a game that isn't reading yet. Ready must still come, after the full set.
    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    public async Task Ready_still_arrives_after_every_setting_when_the_connect_burst_overflows(int queueSize)
    {
        var (_, frame, bridge) = Menu(queueSize: queueSize);
        var connections = 0;
        bridge.GameConnected += () => connections++;
        using var pipe = RawGame();
        Until(() => bridge.Connected, frame); // the burst was queued while the game read nothing

        var reader = new StreamReader(pipe, new UTF8Encoding(false));
        var seen = new HashSet<string>();
        var readyAfter = -1;
        var deadline = Environment.TickCount64 + 10_000;
        while (readyAfter < 0 && Environment.TickCount64 < deadline)
        {
            var reading = reader.ReadLineAsync(TestContext.Current.CancellationToken).AsTask();
            while (!reading.IsCompleted && Environment.TickCount64 < deadline)
            {
                Frame(frame);
                Thread.Sleep(1);
            }

            if (!reading.IsCompleted) break;
            var fields = Wire.Split(await reading ?? "");
            if (fields.At(0) == Wire.Set) seen.Add(fields.At(1));
            if (fields.At(0) == Wire.Ready) readyAfter = seen.Count;
        }

        Assert.True(readyAfter >= 0, "the game never got ready");
        Assert.Equal(3, readyAfter); // Fov, Immortal and Notes all came before it
        Assert.Equal(1, connections);
    }

    [Fact]
    public void GameConnected_waits_until_ready_has_been_queued()
    {
        var posted = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        var longText = new string('x', 64 * 1024);
        var settings = Enumerable.Range(0, 8).Select(i => new BridgeSetting($"Setting{i}", longText));
        using var bridge = new LaniakeaBridge(_name, new BridgeHooks(
            posted.Enqueue, first => settings.Skip(first), () => true, _ => { }, () => false,
            new LaniakeaLog(10, null), (_, _) => null))
        {
            QueueSize = 1,
            CloseWhenGameExits = false,
        };
        var connections = 0;
        bridge.GameConnected += () => connections++;
        using var game = RawGame();
        Assert.True(SpinWait.SpinUntil(() => !posted.IsEmpty, TimeSpan.FromSeconds(5)));
        Assert.True(posted.TryDequeue(out var accept));
        accept();

        // With the game not reading, the first large write blocks and the remaining
        // settings cannot all fit. In particular Ready has not yet been queued.
        Assert.True(bridge.IsSyncing);
        Assert.Equal(0, connections);
    }

    [Fact]
    public void A_real_link_connects_when_there_are_more_settings_than_the_queue_holds()
    {
        var (app, frame, bridge) = Menu(queueSize: 2);
        app.Set(s => s.Fov, 321f);
        using var link = LaniakeaLink.Connect(_name);
        UntilLink(() => link.Connected && bridge.Connected, frame, link);
        UntilLink(() => Math.Abs(link.Get("Fov", -1f) - 321f) < 0.001f, frame, link);
        Assert.True(link.Get("Immortal", false));
    }

    public sealed class CycleSettings
    {
        [Toggle(OnChange = nameof(AChanged))] public bool A;
        [Toggle(OnChange = nameof(BChanged))] public bool B;

        private void AChanged(bool value) => B = !B;
        private void BChanged(bool value) => A = !A;
    }

    // F1: an OnChange cascade (A → B → A) must leave the game with the menu's end values.
    [Fact]
    public void After_an_OnChange_cycle_the_game_has_the_menus_end_values()
    {
        var settings = new CycleSettings();
        var app = LaniakeaMenu.Create(settings, new LaniakeaOptions
        {
            Title = "bridge-cycle-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
        });
        _cleanup.Add(app);
        var bridge = app.OpenBridge(_name);
        bridge.CloseWhenGameExits = false;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();

        using var link = LaniakeaLink.Connect(_name);
        UntilLink(() => link.Connected, frame, link);
        app.Set(s => s.A, true);
        Frame(frame);

        Assert.False(settings.A); // B's handler flipped it back
        UntilLink(() => link.Get("B", false), frame, link);
        // Give a wrong A=true time to arrive, then check the game ends on the menu's value.
        for (var i = 0; i < 20; i++)
        {
            Frame(frame);
            link.Poll();
            Thread.Sleep(5);
        }

        Assert.False(link.Get("A", true));
    }

    // F3: a game that sends "put" in a tight loop queues one piece of menu work per
    // setting, not per line, so the newest value lands in the next frame.
    [Fact]
    public void A_flood_of_puts_applies_the_newest_value_in_one_frame()
    {
        var (app, frame, bridge) = Menu();
        using var pipe = RawGame(protocol: "3");
        Until(() => bridge.Connected, frame);
        _ = DrainInBackground(pipe);

        var flood = new StringBuilder();
        for (var i = 0; i <= 20_000; i++) flood.Append(Wire.Line(Wire.Put, "Fov", (i % 1000).ToString(System.Globalization.CultureInfo.InvariantCulture))).Append('\n');
        flood.Append(Wire.Line(Wire.Put, "Fov", "777")).Append('\n');
        var bytes = Encoding.UTF8.GetBytes(flood.ToString());
        // Synchronous on purpose: the test must stay on the thread that attached the menu (Attach mode).
        pipe.Write(bytes, 0, bytes.Length);

        // The pipe has no buffer: the menu's reader has taken every line once the write is done.
        // With one queued piece of work per name the newest value lands in the next frame or two.
        for (var i = 0; i < 3 && app.Settings.Fov != 777f; i++)
        {
            Frame(frame);
            Thread.Sleep(20);
        }

        Assert.Equal(777f, app.Settings.Fov);
    }

    // F3: work that keeps queueing more work (or a flood from another thread) gets a time
    // budget per frame instead of holding the frame until the queue is empty, which never happens.
    [Fact]
    public void Work_that_keeps_queueing_work_does_not_freeze_the_frame()
    {
        var (app, frame, _) = Menu();
        var runs = 0;
        var stop = false;
        void Again(Settings settings)
        {
            runs++;
            if (!Volatile.Read(ref stop)) app.Set(Again);
        }

        app.Set(Again);
        var started = Environment.TickCount64;
        Frame(frame); // returns: the old drain looped here forever
        Frame(frame);
        Assert.True(Environment.TickCount64 - started < 2000, "a frame took too long");
        Assert.True(runs > 1);

        Volatile.Write(ref stop, true);
        Frame(frame); // the last queued run ends the chain before the menu closes
    }

    // F3: a game calling Note every frame shows a few toasts a second, the rest go to the log only.
    [Fact]
    public void A_flood_of_notes_is_limited_to_a_few_toasts()
    {
        var (app, frame, bridge) = Menu();
        using var pipe = RawGame(protocol: "3");
        Until(() => bridge.Connected, frame);
        _ = DrainInBackground(pipe);
        Laniakea.Host.Notifications.Clear();

        var flood = new StringBuilder();
        for (var i = 0; i < 200; i++) flood.Append(Wire.Line(Wire.Note, "Info", "note " + i)).Append('\n');
        var bytes = Encoding.UTF8.GetBytes(flood.ToString());
        pipe.Write(bytes, 0, bytes.Length); // synchronous: stay on the menu's thread
        Until(() => app.Log.Entries.Count(line => line.Text.Contains("game note: note")) >= 200, frame);
        for (var i = 0; i < 5; i++) Frame(frame);

        Assert.InRange(Laniakea.Host.Notifications.Current.Count(text => text.StartsWith("note ", StringComparison.Ordinal)), 1, LaniakeaBridge.MaxNotesPerSecond * 2);
    }

    // F4: a game that doesn't Poll (a loading screen) while the menu connects, floods
    // changes and goes away must still get MenuConnected and MenuLost. Poll in
    // batches to observe the newest value before disconnect.
    [Fact]
    public void A_game_that_pauses_Poll_still_gets_the_lifecycle_and_the_newest_values()
    {
        var (app, frame, _) = Menu();
        using var link = LaniakeaLink.Connect(_name);
        link.LogTraffic = true; // one Log callback per line: well past the limit
        var events = new List<string>();
        var lines = 0;
        link.MenuConnected += () => events.Add("connected");
        link.MenuLost += () => events.Add("lost");
        link.Changed += (name, value) => events.Add(name + "=" + value);
        link.Log += _ => lines++;

        Until(() => link.Connected, frame); // no Poll: the callbacks wait
        for (var i = 1; i <= 12_000; i++)
        {
            app.Set(s => s.Fov, i % 1000);
            if (i % 200 == 0) Frame(frame);
        }

        app.Set(s => s.Fov, 555f);
        // Wait until the game has 555 and keeps it: a resync after the flood can deliver 555
        // before the older changes still on their way, so seeing it once isn't "caught up".
        var deadline = Environment.TickCount64 + 10_000;
        var steady = 0;
        while (steady < 40 && Environment.TickCount64 < deadline)
        {
            Frame(frame);
            Thread.Sleep(5);
            steady = Math.Abs(link.Get("Fov", -1f) - 555f) < 0.001f ? steady + 1 : 0;
        }

        Assert.True(steady >= 40, "the game never settled on the menu's last value");

        // While connected, bounded polls still deliver the latest coalesced value.
        for (var i = 0; i < 50 && !events.Contains("Fov=555"); i++) link.Poll();

        app.Dispose(); // the menu goes: MenuLost
        deadline = Environment.TickCount64 + 10_000;
        while (link.Connected && Environment.TickCount64 < deadline) Thread.Sleep(5);
        Assert.False(link.Connected);

        while (!events.Contains("lost") && Environment.TickCount64 < deadline)
        {
            link.Poll();
            Thread.Sleep(5);
        }

        Assert.Equal("connected", events.First(e => e is "connected" or "lost"));
        Assert.Equal("lost", events.Last(e => e is "connected" or "lost"));
        var fov = events.Where(e => e.StartsWith("Fov=", StringComparison.Ordinal)).ToList();
        Assert.True(fov[^1] == "Fov=555",
            $"the last Fov change was {fov[^1]}; the last events: {string.Join(" ", events.TakeLast(12))}");
        Assert.True(events.Count(e => e.StartsWith("Fov=", StringComparison.Ordinal)) < 100, "changes to one setting weren't coalesced");
        Assert.True(lines > 0);
    }

    // Reads (and forgets) what the menu sends, so its queue never fills during a test about the other direction.
    private static Task DrainInBackground(NamedPipeClientStream pipe) => Task.Run(async () =>
    {
        var buffer = new byte[4096];
        try
        {
            while (await pipe.ReadAsync(buffer) > 0) { }
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // The test ended.
        }
    });

    [Fact]
    public void Connection_status_survives_faulty_subscribers_and_reserves_the_protocol_for_technical_details()
    {
        var (app, frame, bridge) = Menu();
        var events = new List<string>();
        bridge.GameConnected += () => throw new InvalidOperationException("Bad connection subscriber");
        bridge.GameConnected += () => events.Add("up");
        bridge.GameDisconnected += () => throw new InvalidOperationException("Bad disconnect subscriber");
        bridge.GameDisconnected += () => events.Add("down");
        Assert.Same(bridge, app.Setup.Context.Bridge);
        Assert.Equal("Waiting for game plugin", bridge.Status);
        Assert.Contains("Waiting:", bridge.ConnectionHelp);
        Assert.DoesNotContain("rejected", bridge.ConnectionHelp);
        bridge.OnVersionMismatch(Wire.Protocol + 1);
        Assert.Contains("Last attempt rejected:", bridge.ConnectionHelp);
        Assert.Contains($"peer protocol {Wire.Protocol + 1}", bridge.DiagnosticSummary);
        using (var game = RawGame())
        {
            Until(() => bridge.Connected, frame);
            Assert.Equal("Connected", bridge.Status);
            Assert.Null(bridge.ConnectionHelp);
            Assert.DoesNotContain("Last rejection", bridge.DiagnosticSummary);
            Assert.Contains($"Local protocol {Wire.Protocol}", bridge.DiagnosticSummary);
            Assert.DoesNotContain(bridge.Name, bridge.DiagnosticSummary);
            Assert.Contains("Dropped actions", bridge.DiagnosticSummary);
        }
        Until(() => !bridge.Connected && events.Contains("down"), frame);
        Assert.Equal(["up", "down"], events);
        Assert.Equal("Waiting for game plugin", bridge.Status);
    }

    [Fact]
    public void An_occupied_pipe_reports_stopped_instead_of_waiting()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var taken = new NamedPipeServerStream(Wire.PipeName(_name), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var (_, frame, bridge) = Menu();
        Until(() => !bridge.IsAlive, frame);
        Assert.Equal("Bridge stopped", bridge.Status);
        Assert.Contains("no longer listening", bridge.ConnectionHelp);
        Assert.StartsWith("Stopped", bridge.DiagnosticSummary);
        Assert.DoesNotContain(_name, bridge.DiagnosticSummary);
    }

    // ---- Helpers ----------------------------------------------------------

    private (LaniakeaApp<Settings> App, LaniakeaFrame Frame, LaniakeaBridge Bridge) Menu(int queueSize = 4096)
    {
        var app = LaniakeaMenu.Create(new Settings(), new LaniakeaOptions
        {
            Title = "bridge-r-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        });
        var bridge = app.OpenBridge(_name);
        bridge.QueueSize = queueSize;
        bridge.CloseWhenGameExits = false;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        _cleanup.Add(app);
        return (app, frame, bridge);
    }

    // A game that speaks the protocol by hand: says hello, then leaves the pipe to the test.
    private NamedPipeClientStream RawGame(string protocol = "3")
    {
        var pipe = new NamedPipeClientStream(".", Wire.PipeName(_name), PipeDirection.InOut, PipeOptions.Asynchronous);
        pipe.Connect(5000);
        var hello = Encoding.UTF8.GetBytes(Wire.Line(Wire.Hello, protocol, "0") + "\n");
        pipe.Write(hello, 0, hello.Length);
        pipe.Flush();
        return pipe;
    }

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private static void UntilLink(Func<bool> condition, LaniakeaFrame frame, LaniakeaLink link) => Until(() =>
    {
        link.Poll();
        return condition();
    }, frame);

    private static void Until(Func<bool> condition, LaniakeaFrame frame)
    {
        var deadline = Environment.TickCount64 + 10_000;
        while (true)
        {
            Frame(frame);
            if (condition()) return;
            Assert.True(Environment.TickCount64 < deadline, "Timed out.");
            Thread.Sleep(10);
        }
    }
}
