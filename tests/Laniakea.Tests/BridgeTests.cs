using System.IO.Pipes;
using System.Numerics;
using System.Reflection;
using System.Text;
using ImGuiNET;
using Laniakea.Bridge;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>The menu and a game mod over a real pipe (Laniakea.Bridge's LaniakeaLink on the other end).</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class BridgeTests : IDisposable
{
    public enum Mode { Easy, Hard }

    public sealed class Aim
    {
        [Slider(0, 180)] public float Fov = 90;
        [Toggle] public bool Enabled = true;
    }

    public sealed class Settings
    {
        public int Revives;
        [Toggle] public bool Enabled;
        [Toggle] public bool Immortal = true;
        [Dropdown] public Mode Mode = Mode.Hard;
        [Text] public string Name = "tab\there";
        [Section("Aim")] public Aim Aim = new();
        [Keybind] public Bind Trigger = new(Key.Mouse4, BindMode.Toggle);
        [TextList] public List<string> Friends = ["A", null!, ""];
        [TextList] public List<string> Empty = [];
        [Saved] public List<string> Raw = ["A", null!, ""];
        [NotShared] public bool Hidden = true;
        [NotSaved] public int Draft = 5;
        [Button] public void AddRevives() => Revives++;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-bridge-{Guid.NewGuid():N}");
    private readonly string _name = "test-" + Guid.NewGuid().ToString("N")[..12];
    private readonly List<IDisposable> _cleanup = [];

    public BridgeTests()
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
        foreach (var item in _cleanup) item.Dispose();
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private (LaniakeaApp<Settings> App, LaniakeaFrame Frame, LaniakeaBridge Bridge) Menu(Settings? settings = null, bool themePage = false)
    {
        var app = LaniakeaMenu.Create(settings ?? new Settings(), new LaniakeaOptions
        {
            Title = "bridge-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            ThemePage = themePage,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        });
        var bridge = app.OpenBridge(_name);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        _cleanup.Add(app);
        return (app, frame, bridge);
    }

    private LaniakeaLink Link()
    {
        var link = LaniakeaLink.Connect(_name);
        _cleanup.Add(link);
        return link;
    }

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    // Runs menu frames and game polls until the condition holds (or fails after 5 s).
    private static void Until(Func<bool> condition, LaniakeaFrame? frame, params LaniakeaLink[] links)
    {
        var deadline = Environment.TickCount64 + 5000;
        while (true)
        {
            if (frame is not null) Frame(frame);
            foreach (var link in links) link.Poll();
            if (condition()) return;
            Assert.True(Environment.TickCount64 < deadline, "Timed out.");
            Thread.Sleep(10);
        }
    }

    [Fact]
    public void Every_setting_arrives_before_the_game_hears_connected()
    {
        var (_, frame, bridge) = Menu();
        var link = Link();
        bool? immortalAtConnect = null;
        link.MenuConnected += () => immortalAtConnect = link.Get("Immortal", false);
        Until(() => immortalAtConnect is not null, frame, link);

        Assert.True(immortalAtConnect);
        Assert.True(bridge.Connected);
        Assert.Equal(Mode.Hard, link.Get("Mode", Mode.Easy));
        Assert.Equal(90f, link.Get("Aim.Fov", 0f));
        Assert.Equal("tab\there", link.Get<string>("Name"));
        Assert.Null(link.Get("AddRevives")); // buttons aren't settings
        Assert.Equal(7, link.Get("Missing", 7));
    }

    [Fact]
    public void Only_the_developers_shared_persisted_settings_cross_and_nested_names_stay_distinct()
    {
        var (app, frame, _) = Menu();
        var link = Link();
        Until(() => link.Connected, frame, link);

        Assert.False(link.Get("Enabled", true));      // the top-level row
        Assert.True(link.Get("Aim.Enabled", false));  // the nested row, not the same key
        Assert.Equal(90f, link.Get("Aim.Fov", 0f));
        Assert.False(link.Get("Hidden", false));      // [NotShared]
        Assert.Equal(0, link.Get("Draft", 0));        // [NotSaved]
        Assert.Null(link.Get("Accent"));              // Laniakea UI's own Theme page
        Assert.Null(link.Get("Opacity"));
        Assert.Null(link.Get("Scale"));
        Assert.Null(link.Get("AddRevives"));          // [Button]

        app.Set(s => { s.Enabled = true; s.Hidden = false; s.Draft = 9; });
        Until(() => link.Get("Enabled", false), frame, link);
        Assert.Null(link.Get("Hidden"));               // a change to a [NotShared] row stays home
        Assert.Equal(0, link.Get("Draft", 0));
    }

    [Fact]
    public void A_change_in_the_menu_reaches_the_game()
    {
        var (app, frame, _) = Menu();
        var link = Link();
        Until(() => link.Connected, frame, link);
        var changes = new List<(string, string)>();
        link.Changed += (name, value) => changes.Add((name, value));

        app.Set(s => s.Aim.Fov = 42.5f);
        Until(() => link.Get("Aim.Fov", 0f) == 42.5f && changes.Count > 0, frame, link);
        Assert.Contains(("Aim.Fov", "42.5"), changes);
    }

    [Fact]
    public void Bind_modes_round_trip_hold_toggle_always_and_off()
    {
        var (app, frame, _) = Menu();
        var link = Link();
        Until(() => link.Connected, frame, link);
        Assert.Equal(("Mouse4", LinkBindMode.Toggle), (link.GetBind("Trigger").Key, link.GetBind("Trigger").Mode));

        foreach (var (key, mode) in new[]
        {
            (Key.F, BindMode.Hold),
            (Key.G, BindMode.Toggle),
            (Key.Space, BindMode.Always),
            (Key.None, BindMode.Off),
        })
        {
            app.Set(s => s.Trigger = new Bind(key, mode));
            Until(() =>
            {
                var bind = link.GetBind("Trigger");
                return bind.Mode.ToString() == mode.ToString() && bind.Key == key.ToString();
            }, frame, link);
        }

        Assert.Equal(LinkBindMode.Hold, link.GetBind("Missing", new LinkBind("X", LinkBindMode.Hold)).Mode);
    }

    [Fact]
    public void A_menu_button_runs_the_games_code_on_the_polling_thread()
    {
        var settings = new Settings();
        var (_, frame, _) = Menu(settings);
        var link = Link();
        var ranOn = -1;
        link.On("AddRevives", () => ranOn = Environment.CurrentManagedThreadId);
        Until(() => link.Connected, frame, link);

        ButtonControl.Run("Add revives", new Model.MemberBinding(settings, typeof(Settings).GetMethod(nameof(Settings.AddRevives))!));
        Until(() => ranOn != -1, frame, link);
        Assert.Equal(Environment.CurrentManagedThreadId, ranOn);
        Assert.Equal(0, settings.Revives); // the bridge handled it: no second run in the menu
    }

    [Fact]
    public void MenuConnected_comes_before_MenuToggled_and_all_settings_are_there()
    {
        var (_, frame, _) = Menu();
        var link = Link();
        var order = new List<string>();
        var fov = -1f;
        link.MenuConnected += () =>
        {
            order.Add("connected");
            fov = link.Get("Aim.Fov", -1f);
        };
        link.MenuToggled += open => order.Add(open ? "toggled-on" : "toggled-off");
        Until(() => order.Contains("connected") && order.Contains("toggled-on"), frame, link);

        Assert.Equal(90f, fov);
        Assert.True(order.IndexOf("connected") < order.IndexOf("toggled-on"),
            $"Events arrived as {string.Join(", ", order)}.");
    }

    [Fact]
    public void A_menu_button_runs_once_and_is_marked_handled_only_while_connected()
    {
        var settings = new Settings();
        var (app, frame, _) = Menu(settings);
        var link = Link();
        var runs = 0;
        var handled = false;
        app.ButtonPressed += press => handled = press.Handled;
        link.On("AddRevives", () => runs++);
        Until(() => link.Connected, frame, link);

        ButtonControl.Run("Add revives", new Model.MemberBinding(settings, typeof(Settings).GetMethod(nameof(Settings.AddRevives))!));
        Until(() => runs == 1, frame, link);
        for (var i = 0; i < 20; i++)
        {
            Frame(frame);
            link.Poll();
            Thread.Sleep(5);
        }

        Assert.Equal(1, runs);            // once in the game
        Assert.Equal(0, settings.Revives); // and not again locally
        Assert.True(handled, "The bridge did not mark the press handled.");

        // Without a game the local [Button] method is the one that runs.
        app.Dispose(); // one running menu per process
        var (loose, looseFrame, _) = Menu();
        var localHandled = true;
        loose.ButtonPressed += press => localHandled = press.Handled;
        ButtonControl.Run("Add revives", new Model.MemberBinding(loose.Settings, typeof(Settings).GetMethod(nameof(Settings.AddRevives))!));
        Frame(looseFrame);
        Assert.False(localHandled);
        Assert.Equal(1, loose.Settings.Revives);
        loose.Dispose();
    }

    [Fact]
    public void Built_in_button_stays_local_while_developer_button_is_forwarded()
    {
        var settings = new Settings();
        var (app, frame, _) = Menu(settings, themePage: true);
        var link = Link();
        var remoteRuns = 0;
        var builtInOnGame = 0;
        link.On(nameof(Settings.AddRevives), () => remoteRuns++);
        link.On("TestNotification", () => builtInOnGame++);
        var presses = new List<ButtonPress>();
        app.ButtonPressed += presses.Add;
        Until(() => link.Connected, frame, link);

        void Press(string member)
        {
            var row = Assert.Single(app.Setup.Model.AllRows, row => row.Member?.Name == member);
            ButtonControl.Run(row.Label, row.Member, builtIn: row.Store == Model.Rows.MenuStore);
        }

        Notifications.Clear();
        Press("TestNotification");
        Press(nameof(Settings.AddRevives));
        Until(() => remoteRuns == 1, frame, link);

        Assert.Equal(0, settings.Revives);
        Assert.Single(Notifications.Current, text => text == "This is a notification");
        Assert.Equal(0, builtInOnGame);
        Assert.Equal(1, remoteRuns);
        Assert.Equal(2, presses.Count);
        Assert.False(presses[0].Handled);
        Assert.True(presses[1].Handled);
    }

    [Fact]
    public void Heartbeats_keep_a_healthy_connection_alive_past_the_read_timeout()
    {
        var (_, frame, bridge) = Menu();
        // Keep enough wall-clock headroom for Windows thread scheduling, while
        // still holding the same live session for longer than the idle timeout.
        bridge.ReadTimeout = TimeSpan.FromSeconds(2);
        var connections = 0;
        var losses = 0;
        bridge.GameConnected += () => connections++;
        bridge.GameDisconnected += () => losses++;
        var link = Link();
        link.Heartbeat = TimeSpan.FromMilliseconds(100);
        Until(() => link.Connected && bridge.Connected, frame, link);

        var deadline = Environment.TickCount64 + 2400;
        while (Environment.TickCount64 < deadline)
        {
            Frame(frame);
            link.Poll();
            Thread.Sleep(10);
        }

        Assert.True(bridge.Connected, "The menu dropped a game that was sending heartbeats.");
        Assert.True(link.Connected);
        Assert.Equal(1, connections);
        Assert.Equal(0, losses);
    }

    // F8: each link has its own heartbeat, kept inside the menu's read timeout.
    [Fact]
    public void Each_link_keeps_its_own_heartbeat_within_the_menus_timeout()
    {
        var beat = LaniakeaLink.HeartbeatInterval;
        try
        {
            using var first = LaniakeaLink.Connect("beat-" + Guid.NewGuid().ToString("N")[..8]);
            using var second = LaniakeaLink.Connect("beat-" + Guid.NewGuid().ToString("N")[..8]);
            first.Heartbeat = TimeSpan.FromMinutes(1);
            Assert.Equal(TimeSpan.FromSeconds(5), first.Heartbeat); // never past the menu's 15 s timeout
            Assert.Equal(beat, second.Heartbeat);

            second.Heartbeat = TimeSpan.Zero;
            Assert.Equal(TimeSpan.FromMilliseconds(50), second.Heartbeat);

            LaniakeaLink.HeartbeatInterval = TimeSpan.FromHours(1);
            Assert.Equal(TimeSpan.FromSeconds(5), LaniakeaLink.HeartbeatInterval);
            Assert.Equal(TimeSpan.FromSeconds(5), first.Heartbeat); // the default doesn't touch existing links
        }
        finally
        {
            LaniakeaLink.HeartbeatInterval = beat;
        }
    }

    [Fact]
    public void Lists_use_one_format_both_ways_including_null_and_empty_entries()
    {
        var (_, frame, bridge) = Menu();
        var link = Link();
        Until(() => link.Connected, frame, link);

        Assert.Equal(["A", null!, ""], link.Get<List<string>>("Raw")!); // menu -> game, nulls kept
        Assert.Empty(link.Get("Empty", new List<string> { "fallback" })!);

        link.Publish("Published", new List<string> { "X", null!, "" });
        Until(() => bridge.Value("Published") is not null, frame, link);
        Assert.Equal(["X", null!, ""], bridge.Value<List<string>>("Published")!); // game -> menu

        link.Publish("None", new List<string>());
        Until(() => bridge.Value("None") is not null, frame, link);
        Assert.Empty(bridge.Value<List<string>>("None")!);
    }

    [Fact]
    public void Published_values_and_menu_open_state_cross_over()
    {
        var (app, frame, bridge) = Menu();
        var link = Link();
        Until(() => link.Connected && link.MenuOpen, frame, link);
        Assert.True(link.MenuOpen);

        link.Publish("Enemies", 12);
        link.Note("Saved", LinkNotice.Success);
        Until(() => bridge.Value("Enemies", 0) == 12, frame, link);

        app.Visible = false;
        Until(() => !link.MenuOpen, frame, link);
    }

    [Fact]
    public void Closing_the_menu_turns_the_game_side_off()
    {
        var (app, frame, _) = Menu();
        var link = Link();
        var lost = 0;
        link.MenuLost += () => lost++;
        Until(() => link.Connected, frame, link);
        Assert.True(link.Get("Immortal", false));

        app.Stop();
        Until(() => lost == 1, frame, link);
        Assert.False(link.Connected);
        Assert.False(link.Get("Immortal", false)); // every setting falls back: features off
    }

    [Fact]
    public void The_game_quitting_closes_the_menu_after_the_grace_period()
    {
        var (app, frame, bridge) = Menu();
        bridge.GracePeriod = TimeSpan.FromMilliseconds(200);
        var left = 0;
        bridge.GameDisconnected += () => left++;
        var link = Link();
        Until(() => bridge.Connected, frame, link);

        link.Dispose();
        Until(() => left == 1 && !app.IsRunning, frame);
    }

    [Fact]
    public void A_game_restart_inside_the_grace_period_keeps_the_menu()
    {
        var (app, frame, bridge) = Menu();
        bridge.GracePeriod = TimeSpan.FromSeconds(3);
        var first = Link();
        Until(() => bridge.Connected, frame, first);
        first.Dispose();
        Until(() => !bridge.Connected, frame);

        var second = Link();
        Until(() => bridge.Connected, frame, second);
        Assert.True(app.IsRunning);
    }

    [Fact]
    public void A_transport_without_a_valid_hello_cannot_extend_the_reconnect_grace()
    {
        var (app, frame, bridge) = Menu();
        bridge.GracePeriod = TimeSpan.FromSeconds(1);
        bridge.HandshakeTimeout = TimeSpan.FromSeconds(15);
        var first = Link();
        Until(() => first.Connected, frame, first);
        first.Dispose();

        using var incomplete = new NamedPipeClientStream(".", Wire.PipeName(_name), PipeDirection.InOut);
        incomplete.Connect(5000);

        // A pipe connection without an accepted hello is not a game restart.
        Until(() => !app.IsRunning, frame);
        Assert.True(app.Closed.IsCompleted);
    }

    [Fact]
    public void A_retired_peers_queued_handshake_and_put_do_not_run_for_its_replacement()
    {
        var (app, frame, bridge) = Menu();
        bridge.CloseWhenGameExits = false;
        var connected = 0;
        var disconnected = 0;
        bridge.GameConnected += () => connected++;
        bridge.GameDisconnected += () => disconnected++;

        using (var first = new NamedPipeClientStream(".", Wire.PipeName(_name), PipeDirection.InOut))
        {
            first.Connect(5000);
            using var writer = new StreamWriter(first, new UTF8Encoding(false), leaveOpen: true) { NewLine = "\n", AutoFlush = true };
            writer.WriteLine(Wire.Line(Wire.Hello, Wire.Protocol.ToString(), Environment.ProcessId.ToString()));
            writer.WriteLine(Wire.Line(Wire.Put, "Aim.Fov", "12"));
            Assert.True(SpinWait.SpinUntil(() => app.Lifecycle.Posted.Count >= 2, TimeSpan.FromSeconds(5)));
        }

        Assert.True(SpinWait.SpinUntil(() => app.Lifecycle.Posted.Count >= 3, TimeSpan.FromSeconds(5)));
        var second = Link();
        var clientConnected = 0;
        second.MenuConnected += () => clientConnected++;
        Assert.True(SpinWait.SpinUntil(() => app.Lifecycle.Posted.Count >= 4, TimeSpan.FromSeconds(5)));
        Until(() => second.Connected && bridge.Connected, frame, second);
        Frame(frame);
        second.Poll();
        Assert.Equal(1, connected);
        Assert.Equal(1, clientConnected);
        Assert.Equal(0, disconnected); // the menu had not reported the retired peer connected
        Assert.Equal(90f, app.Settings.Aim.Fov);
        Assert.Equal(90f, second.Get("Aim.Fov", -1f));
    }

    [Fact]
    public void The_menu_can_stay_open_between_game_sessions()
    {
        var (app, frame, bridge) = Menu();
        bridge.CloseWhenGameExits = false;
        bridge.GracePeriod = TimeSpan.FromMilliseconds(50);
        var link = Link();
        Until(() => bridge.Connected, frame, link);
        link.Dispose();
        Until(() => !bridge.Connected, frame);
        for (var i = 0; i < 20; i++)
        {
            Frame(frame);
            Thread.Sleep(10);
        }

        Assert.True(app.IsRunning);
    }

    [Fact]
    public void The_menu_follows_the_connected_games_window()
    {
        var (app, frame, bridge) = Menu();
        var link = Link();
        Until(() => bridge.Connected, frame, link);
        var runtime = app.Runtime!;
        Assert.NotNull(runtime.Target);
    }

    [Fact]
    public void The_bridge_speaks_a_range_of_formats()
    {
        Assert.Equal(4, Wire.Protocol); // 4: the menu sends heartbeats too (audit C2)
        Assert.Equal(3, Wire.MinProtocol); // a protocol-3 game or menu still connects
        Assert.True(Wire.MinProtocol <= Wire.Protocol);
        Assert.True(Wire.TryVersion("3", out var current));
        Assert.True(Wire.Supports(current));
        Assert.False(Wire.Supports(Wire.MinProtocol - 1));
        Assert.False(Wire.Supports(Wire.Protocol + 1));
        Assert.False(Wire.TryVersion("unknown", out _));
    }

    [Theory]
    [InlineData(3, 3, 3)]     // a game from before negotiation: one version
    [InlineData(3, 9, 4)]     // a newer game that still speaks this one
    [InlineData(1, 3, 3)]
    [InlineData(4, 9, 4)]     // a newer game whose oldest format is this side's newest
    [InlineData(5, 9, -1)]    // only newer formats
    [InlineData(1, 2, -1)]    // only older formats
    [InlineData(5, 3, -1)]    // an empty range
    public void Both_sides_agree_on_the_highest_shared_format(int min, int max, int agreed)
    {
        Assert.Equal(agreed, Wire.Negotiate(min, max));
    }

    [Fact]
    public async Task A_newer_game_that_still_speaks_this_format_is_answered_in_it()
    {
        var (_, frame, bridge) = Menu();
        using var pipe = new NamedPipeClientStream(".", Wire.PipeName(_name), PipeDirection.InOut);
        pipe.Connect(5000);
        var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
        var reader = new StreamReader(pipe, new UTF8Encoding(false));
        writer.WriteLine(Wire.Line(Wire.Hello, (Wire.Protocol + 5).ToString(), Environment.ProcessId.ToString(), Wire.MinProtocol.ToString()));
        var first = reader.ReadLineAsync(TestContext.Current.CancellationToken).AsTask();
        Until(() => first.IsCompleted, frame);
        Assert.Equal(new[] { Wire.Hello, Wire.Protocol.ToString() }, Wire.Split((await first)!));
        Assert.False(bridge.VersionMismatch);
    }

    // A closing menu still holds the pipe name for a moment: the new menu tries again and takes it over.
    [Fact]
    public void A_bridge_takes_over_a_name_that_is_freed_shortly_after()
    {
        var holder = new NamedPipeServerStream(Wire.PipeName(_name), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.FirstPipeInstance);
        var (_, frame, bridge) = Menu();
        Thread.Sleep(1500); // the bridge has failed to open at least once
        holder.Dispose();
        var link = Link();
        var deadline = Environment.TickCount64 + 8000;
        while (!(link.Connected && bridge.Connected))
        {
            Frame(frame);
            link.Poll();
            Assert.True(Environment.TickCount64 < deadline, "The bridge did not take over the freed name.");
            Thread.Sleep(10);
        }
    }

    [Theory]
    [InlineData("2")]
    [InlineData("99")]
    public void A_different_protocol_is_refused_with_a_clear_message(string offered)
    {
        var (app, frame, bridge) = Menu();
        using var pipe = new NamedPipeClientStream(".", Wire.PipeName(_name), PipeDirection.InOut);
        pipe.Connect(5000);
        var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
        var reader = new StreamReader(pipe, new UTF8Encoding(false));
        writer.WriteLine(Wire.Line(Wire.Hello, offered, "1"));
        var answer = Wire.Split(reader.ReadLine()!);
        Assert.Equal(Wire.Error, answer[0]);
        Assert.Equal("The game plugin and menu don't match. Install both from the same mod release.", answer[1]);
        Assert.True(bridge.VersionMismatch);
        Assert.Equal(int.Parse(offered), bridge.LastRejectedProtocol);
        Assert.Contains(app.Log.Entries, entry => entry.Text == Wire.VersionMismatchMessage);
        Assert.DoesNotContain(app.Log.Entries, entry => entry.Text.Contains("expects protocol"));
        Frame(frame);
        Assert.False(bridge.Connected);
        pipe.Dispose();

        var link = Link();
        Until(() => link.Connected && bridge.Connected, frame, link);
        Assert.False(bridge.VersionMismatch);
        Assert.Null(link.Problem);
    }

    [Fact]
    public void Shared_setting_diagnostics_follow_the_handshake_without_exposing_values()
    {
        var (app, _, bridge) = Menu();
        var fields = bridge.SharedSettings;
        Assert.Contains("Aim.Fov  ·  float", fields);
        Assert.DoesNotContain(fields, field => field.Contains("Draft") || field.Contains("Hidden"));
        Assert.DoesNotContain(fields, field => field.Contains(app.Settings.Name));
        Assert.Equal(new GameSettings(app.Setup, () => { }).SlotsFrom(0).Where(item => item.Available).Select(item => item.Name),
            fields.Select(field => field.Split("  ·  ")[0]));
    }

    [Fact]
    public void A_throwing_callback_never_escapes_Poll_and_the_rest_still_run()
    {
        var (app, frame, _) = Menu();
        var link = Link();
        var failed = new List<Exception>();
        var received = new HashSet<string>();
        link.CallbackFailed += _ => throw new InvalidOperationException("bad error listener");
        link.CallbackFailed += failed.Add;
        link.MenuConnected += () => throw new InvalidOperationException("connected");
        link.Changed += (_, _) => throw new InvalidOperationException("changed");
        link.MenuToggled += _ => throw new InvalidOperationException("toggled");
        link.MenuLost += () => throw new InvalidOperationException("lost");
        link.MenuConnected += () => received.Add("connected");
        link.Changed += (_, _) => received.Add("changed");
        link.MenuToggled += _ => received.Add("toggled");
        link.MenuLost += () => received.Add("lost");
        link.On("AddRevives", () => throw new InvalidOperationException("button"));

        Until(() => link.Connected, frame, link);
        app.Set(s => s.Aim.Fov = 41f);
        Until(() => link.Get("Aim.Fov", 0f) == 41f, frame, link);
        app.Visible = false;
        Until(() => failed.Exists(error => error.Message == "toggled"), frame, link);
        app.Visible = true;
        ButtonControl.Run("Add revives", new Model.MemberBinding(app.Settings, typeof(Settings).GetMethod(nameof(Settings.AddRevives))!));
        Until(() => failed.Count >= 5, frame, link);
        app.Stop();
        Until(() => failed.Exists(error => error.Message == "lost"), frame, link);
        Assert.True(received.SetEquals(["connected", "changed", "toggled", "lost"]));
    }

    [Fact]
    public void A_client_that_never_says_hello_is_dropped_and_the_real_game_connects()
    {
        var (_, frame, bridge) = Menu();
        var handshake = bridge.HandshakeTimeout;
        var read = bridge.ReadTimeout;
        try
        {
            bridge.HandshakeTimeout = TimeSpan.FromMilliseconds(200);
            bridge.ReadTimeout = TimeSpan.FromMilliseconds(500);
            using var stalled = new NamedPipeClientStream(".", Wire.PipeName(_name), PipeDirection.InOut);
            stalled.Connect(5000); // accepted, then silent

            var link = Link();
            Until(() => link.Connected && bridge.Connected, frame, link);
        }
        finally
        {
            bridge.HandshakeTimeout = handshake;
            bridge.ReadTimeout = read;
        }
    }

    [Fact]
    public void A_client_that_stalls_after_its_hello_is_dropped_too()
    {
        var (_, frame, bridge) = Menu();
        var handshake = bridge.HandshakeTimeout;
        var read = bridge.ReadTimeout;
        try
        {
            bridge.HandshakeTimeout = TimeSpan.FromMilliseconds(500);
            bridge.ReadTimeout = TimeSpan.FromMilliseconds(200);
            using var stalled = new NamedPipeClientStream(".", Wire.PipeName(_name), PipeDirection.InOut);
            stalled.Connect(5000);
            var writer = new StreamWriter(stalled, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
            writer.WriteLine(Wire.Line(Wire.Hello, Wire.Protocol.ToString(), Environment.ProcessId.ToString()));

            var link = Link();
            Until(() => link.Connected && bridge.Connected, frame, link);
        }
        finally
        {
            bridge.HandshakeTimeout = handshake;
            bridge.ReadTimeout = read;
        }
    }

    // Audit C1: the refusal is written with a time limit, so a client that never reads it can't hold the listener.
    [Fact]
    public void A_refused_client_that_never_reads_does_not_block_the_next_game()
    {
        var (_, frame, bridge) = Menu();
        using var refused = new NamedPipeClientStream(".", Wire.PipeName(_name), PipeDirection.InOut);
        refused.Connect(5000);
        var writer = new StreamWriter(refused, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
        writer.WriteLine("not a hello"); // refused; this client never reads the answer

        using var next = new NamedPipeClientStream(".", Wire.PipeName(_name), PipeDirection.InOut);
        var started = Environment.TickCount64;
        next.Connect(5000);
        Assert.InRange(Environment.TickCount64 - started, 0, 2500);
    }

    // Audit C2: an idle menu sends "beat" to a game that speaks protocol 4, never to a protocol-3 game.
    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void An_idle_menu_beats_only_for_a_game_that_expects_it(int protocol, bool beats)
    {
        var (_, frame, bridge) = Menu();
        bridge.BeatInterval = TimeSpan.FromMilliseconds(100);
        using var pipe = new NamedPipeClientStream(".", Wire.PipeName(_name), PipeDirection.InOut, PipeOptions.Asynchronous);
        pipe.Connect(5000);
        var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
        var reader = new StreamReader(pipe, new UTF8Encoding(false));
        writer.WriteLine(Wire.Line(Wire.Hello, protocol.ToString(), Environment.ProcessId.ToString(), "3"));
        var lines = new List<string>();
        var reading = Task.Run(() =>
        {
            while (reader.ReadLine() is { } line) lock (lines) lines.Add(line);
        }, TestContext.Current.CancellationToken);
        Until(() => { lock (lines) return lines.Contains(Wire.Ready); }, frame);
        var until = Environment.TickCount64 + 1000;
        while (Environment.TickCount64 < until)
        {
            Frame(frame);
            writer.WriteLine(Wire.Beat); // the game's own beat keeps it connected
            Thread.Sleep(20);
        }

        lock (lines) Assert.Equal(beats, lines.Contains(Wire.Beat));
        lock (lines) Assert.Equal(Wire.Line(Wire.Hello, protocol.ToString()), lines[0]);
    }

    // Fresh review, finding 3 (replaces review V7): "beat" comes from the send thread. A menu that
    // draws no frames for a while (device recovery, a minimized attached host) keeps beating, so the
    // game keeps its settings instead of dropping the menu and falling back to the defaults.
    [Fact]
    public void A_menu_that_stops_drawing_keeps_beating()
    {
        var (_, frame, bridge) = Menu();
        bridge.BeatInterval = TimeSpan.FromMilliseconds(100);
        using var pipe = new NamedPipeClientStream(".", Wire.PipeName(_name), PipeDirection.InOut, PipeOptions.Asynchronous);
        pipe.Connect(5000);
        var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
        var reader = new StreamReader(pipe, new UTF8Encoding(false));
        writer.WriteLine(Wire.Line(Wire.Hello, Wire.Protocol.ToString(), Environment.ProcessId.ToString(), "3"));
        var lines = new List<string>();
        var reading = Task.Run(() =>
        {
            while (reader.ReadLine() is { } line) lock (lines) lines.Add(line);
        }, TestContext.Current.CancellationToken);
        Until(() => { lock (lines) return lines.Contains(Wire.Ready); }, frame);

        var until = Environment.TickCount64 + 600;
        while (Environment.TickCount64 < until)
        {
            Frame(frame);
            writer.WriteLine(Wire.Beat);
            Thread.Sleep(20);
        }

        int drawing;
        lock (lines) drawing = lines.Count(line => line == Wire.Beat);
        Assert.True(drawing > 0); // beats while frames run

        until = Environment.TickCount64 + 1000; // ten intervals with no frame at all
        while (Environment.TickCount64 < until)
        {
            writer.WriteLine(Wire.Beat);
            Thread.Sleep(20);
        }

        lock (lines) Assert.True(lines.Count(line => line == Wire.Beat) - drawing >= 3); // ten intervals, no frame: still beating
    }

    [Fact]
    public void One_bridge_per_menu()
    {
        var (app, _, _) = Menu();
        Assert.Throws<InvalidOperationException>(() => app.OpenBridge("other"));
    }

    [Theory]
    [InlineData("plain")]
    [InlineData("tab\tnew\nline\rback\\slash")]
    [InlineData("")]
    [InlineData("trailing\\")]
    public void Any_text_survives_the_wire(string text)
    {
        var fields = Wire.Split(Wire.Line("set", text, "x"));
        Assert.Equal(["set", text, "x"], fields);
    }

    [Fact]
    public void A_typo_in_a_setting_name_is_logged_once_with_the_closest_name()
    {
        var (_, frame, _) = Menu();
        var link = Link();
        var lines = new List<string>();
        link.Log += lines.Add;
        Until(() => link.Connected, frame, link);

        Assert.False(link.Get("Imortal", false));
        Assert.False(link.Get("Imortal", false));
        Until(() => lines.Any(line => line.Contains("Imortal")), frame, link);
        var warning = Assert.Single(lines, line => line.Contains("Imortal"));
        Assert.Contains("Did you mean \"Immortal\"?", warning);
        Assert.Contains(lines, line => line.StartsWith("Connected to the menu's bridge"));
    }

    [Fact]
    public void A_value_that_does_not_convert_is_logged()
    {
        var (_, frame, _) = Menu();
        var link = Link();
        var lines = new List<string>();
        link.Log += lines.Add;
        Until(() => link.Connected, frame, link);

        Assert.Equal(7, link.Get("Name", 7));
        Until(() => lines.Any(line => line.Contains("doesn't convert to Int32")), frame, link);
    }

    [Fact]
    public void A_press_with_no_handler_is_logged_with_the_closest_registered_name()
    {
        var settings = new Settings();
        var (_, frame, _) = Menu(settings);
        var link = Link();
        var lines = new List<string>();
        link.Log += lines.Add;
        link.On("AddRevive", () => { });
        Until(() => link.Connected, frame, link);

        ButtonControl.Run("Add revives", new Model.MemberBinding(settings, typeof(Settings).GetMethod(nameof(Settings.AddRevives))!));
        Until(() => lines.Any(line => line.Contains("nothing is registered with On(\"AddRevives\")")), frame, link);
        Assert.Contains(lines, line => line.Contains("Did you mean \"AddRevive\"?"));
    }

    [Fact]
    public void Traffic_is_logged_on_both_sides_when_asked()
    {
        var (app, frame, bridge) = Menu();
        bridge.LogTraffic = true;
        var link = Link();
        link.LogTraffic = true;
        var lines = new List<string>();
        link.Log += lines.Add;
        Until(() => link.Connected && lines.Contains("← ready"), frame, link);

        link.Publish("Enemies", 3);
        Until(() => bridge.Value("Enemies", 0) == 3, frame, link);
        // Not "→ hello": the link may send it before the test turns LogTraffic on.
        Until(() => lines.Contains("→ pub Enemies 3"), frame, link);
        var menuLog = string.Join("\n", app.Log.Entries.Select(entry => entry.Text));
        Assert.Contains("→ ready", menuLog);
        Assert.Contains("← pub Enemies 3", menuLog);
    }

    [Fact]
    public void The_menu_logs_the_game_connecting_publishing_and_its_notes()
    {
        var (app, frame, bridge) = Menu();
        var link = Link();
        Until(() => link.Connected, frame, link);

        link.Publish("Enemies", 3);
        link.Note("Saved", LinkNotice.Success);
        Until(() => bridge.Value("Enemies", 0) == 3 && app.Log.Entries.Any(entry => entry.Text.Contains("game note: Saved")), frame, link);
        var menuLog = string.Join("\n", app.Log.Entries.Select(entry => entry.Text));
        Assert.Contains("game connected", menuLog);
        Assert.Contains("the game publishes \"Enemies\"", menuLog);
        Assert.DoesNotContain("→", menuLog); // traffic stays out unless asked
    }

    public sealed class Profile
    {
        public string Name = "first";
        [NotShared] public string Local = "private-path";
        [NotSaved] public string Secret = "private-token";
    }

    public sealed class ProtectedSettings
    {
        [Saved] public List<Profile> Profiles = [new()];
    }

    [Fact]
    public void Hidden_saved_lists_use_the_same_projection_on_connect_and_live_changes()
    {
        var app = LaniakeaMenu.Create(new ProtectedSettings(), new LaniakeaOptions
            { Title = _name, DataDirectory = _folder, AutoSave = false });
        _cleanup.Add(app);
        var bridge = app.OpenBridge(_name);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        var link = Link();
        Until(() => link.Connected, frame, link);
        void Check(string name)
        {
            var json = link.Get("Profiles", "");
            Assert.Contains(name, json);
            Assert.DoesNotContain("private-", json);
            Assert.DoesNotContain("Secret", json);
            Assert.DoesNotContain("Local", json);
        }
        Check("first");
        var received = new List<string>();
        link.Changed += (key, value) => { if (key == "Profiles") received.Add(value); };
        app.Set(s => s.Profiles[0].Name = "second");
        Until(() => received.Count != 0, frame, link);
        Check("second");
        Assert.All(received, value => Assert.DoesNotContain("private-", value));
        Assert.False(bridge.SyncIncomplete);
        Assert.Null(link.Problem);
    }
}
