using System.IO.Pipes;
using System.Numerics;
using System.Text;
using ImGuiNET;
using Laniakea.Bridge;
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

        // The game reads nothing: the pipe's buffer and then the queue fill up.
        for (var i = 0; i < 50_000; i++) app.Set(s => s.Fov, i % 900);
        app.Set(s => s.Fov, 999f);
        Frame(frame);
        Until(() => app.Log.Entries.Any(line => line.Text.Contains("stopped reading")), frame);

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

    [Fact]
    public async Task The_game_side_refuses_a_menu_with_another_protocol()
    {
        using var server = new NamedPipeServerStream(Wire.PipeName(_name), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        var link = LaniakeaLink.Connect(_name);
        _cleanup.Add(link);
        var logged = new List<string>();
        link.Log += logged.Add;
        var cancellation = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);

        var reader = new StreamReader(server, new UTF8Encoding(false));
        var writer = new StreamWriter(server, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
        Assert.StartsWith("hello\t3", await reader.ReadLineAsync(cancellation));
        // The refusal comes on hello; no "ready" after it. On Windows the link has
        // already hung up then, and writing it would throw "Pipe is broken".
        await writer.WriteLineAsync("hello\t99");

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
        Assert.Contains("protocol 99", link.Problem);
        Assert.Contains(logged, line => line.Contains("refused the menu"));
    }

    [Fact]
    public async Task The_game_side_says_why_it_dropped_an_oversized_line()
    {
        using var server = new NamedPipeServerStream(Wire.PipeName(_name), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        var link = LaniakeaLink.Connect(_name);
        _cleanup.Add(link);
        var logged = new List<string>();
        link.Log += logged.Add;
        var cancellation = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);

        var reader = new StreamReader(server, new UTF8Encoding(false));
        Assert.StartsWith("hello\t3", await reader.ReadLineAsync(cancellation));
        var junk = Encoding.UTF8.GetBytes("hello\t2\nset\tBig\t" + new string('x', LineFramer.MaxLineBytes + 10));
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
    private NamedPipeClientStream RawGame()
    {
        var pipe = new NamedPipeClientStream(".", Wire.PipeName(_name), PipeDirection.InOut, PipeOptions.Asynchronous);
        pipe.Connect(5000);
        var hello = Encoding.UTF8.GetBytes(Wire.Line(Wire.Hello, "2", "0") + "\n");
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
