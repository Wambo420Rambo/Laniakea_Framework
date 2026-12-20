using System.Text.Json.Serialization;
using Laniakea.Bridge;
using Laniakea.Tests.Shared;

namespace Laniakea.Tests;

// Values both bridge sides must read the same way.
public sealed class BridgeValueAgreementTests
{
    public sealed class Aliased
    {
        [JsonPropertyName("score_value")] public int Score;
        [JsonPropertyName("display")] public string Name { get; set; } = "";
    }

    public sealed class RequiredAliased
    {
        [JsonPropertyName("score_value")] public required int Score { get; set; }
    }

    // A required member with a JSON name: the old member name satisfies it too, but one of them must be there.
    [Theory]
    [InlineData("""[{"Score":3}]""", true)]
    [InlineData("""[{"score_value":3}]""", true)]
    [InlineData("""[{}]""", false)]
    public void A_required_member_is_read_under_either_name(string text, bool reads)
    {
        Assert.Equal(reads, BridgeText.TryParse(text, out List<RequiredAliased> items));
        if (reads) Assert.Equal(3, items[0].Score);
    }

    public struct RequiredAliasedStruct
    {
        [JsonPropertyName("score_value")] public required int Score { get; set; }
    }

    [Theory]
    [InlineData("""[{"Score":3}]""", true)]
    [InlineData("""[{"score_value":3}]""", true)]
    [InlineData("""[{}]""", false)]
    public void A_required_struct_member_is_read_under_either_name(string text, bool reads)
    {
        Assert.Equal(reads, BridgeText.TryParse(text, out List<RequiredAliasedStruct> items));
        if (reads) Assert.Equal(3, items[0].Score);
    }

    public sealed class WithMap
    {
        public Dictionary<string, int> Counts = [];
    }

    public sealed class WithBytes
    {
        public byte[] Data = [];
    }

    public sealed class WithSet
    {
        public HashSet<string> Tags = [];
    }

    private static bool GameParse(Type type, string text, out object? value)
    {
        var parse = typeof(Laniakea.Bridge.Values).GetMethods().Single(m => m.Name == "TryParse" && m.IsGenericMethodDefinition).MakeGenericMethod(type);
        var arguments = new object?[] { text, null };
        var ok = (bool)parse.Invoke(null, arguments)!;
        value = arguments[1];
        return ok;
    }

    // N1: a JSON name goes both ways, on both sides.
    [Fact]
    public void Json_names_cross_the_bridge_in_both_directions()
    {
        var items = new List<Aliased> { new() { Score = 42, Name = "Ann" } };
        var fromMenu = BridgeText.Format(items);
        Assert.True(GameParse(typeof(List<Aliased>), fromMenu, out var onGame));
        var game = Assert.Single(Assert.IsType<List<Aliased>>(onGame));
        Assert.Equal((42, "Ann"), (game.Score, game.Name));

        var fromGame = Laniakea.Bridge.Values.Format(items);
        Assert.Contains("\"score_value\":42", fromGame);
        Assert.Contains("\"display\":\"Ann\"", fromGame);
        Assert.True(BridgeText.TryParse(fromGame, out List<Aliased> onMenu));
        Assert.Equal((42, "Ann"), (onMenu[0].Score, onMenu[0].Name));
    }

    // Review V3: a 1.5.1 game writes member names; the menu still reads them, and writes JSON names.
    [Fact]
    public void The_menu_reads_member_names_from_an_older_game()
    {
        Assert.True(BridgeText.TryParse("""[{"Score":42,"Name":"Ann"}]""", out List<Aliased> old));
        Assert.Equal((42, "Ann"), (old[0].Score, old[0].Name));
        Assert.True(BridgeText.TryParse("""[{"score_value":7,"display":"Bo"}]""", out List<Aliased> current));
        Assert.Equal((7, "Bo"), (current[0].Score, current[0].Name));
        var written = BridgeText.Format(old);
        Assert.Contains("\"score_value\":42", written);
        Assert.DoesNotContain("\"Score\"", written);
    }

    // N2: a dictionary inside a list item keeps its entries both ways.
    [Fact]
    public void A_dictionary_in_a_list_item_crosses_the_bridge()
    {
        var items = new List<WithMap> { new() { Counts = { ["kills"] = 7, ["deaths"] = 2 } } };
        Assert.True(GameParse(typeof(List<WithMap>), BridgeText.Format(items), out var onGame));
        Assert.Equal(items[0].Counts, Assert.Single(Assert.IsType<List<WithMap>>(onGame)).Counts);

        var fromGame = Laniakea.Bridge.Values.Format(items);
        Assert.True(BridgeText.TryParse(fromGame, out List<WithMap> onMenu), fromGame);
        Assert.Equal(items[0].Counts, onMenu[0].Counts);
    }

    // N2: what the game can't build is refused, not read as empty.
    [Fact]
    public void A_dictionary_the_game_cant_build_is_refused()
    {
        Assert.False(GameParse(typeof(List<WithMap>), """[{"Counts":{"kills":"many"}}]""", out _));
        Assert.False(GameParse(typeof(List<WithMap>), """[{"Counts":[1,2]}]""", out _));
    }

    // N10: byte[] is a JSON array of numbers on both sides; the game still reads an old menu's Base64.
    [Fact]
    public void Bytes_are_a_json_array_on_both_sides()
    {
        byte[] bytes = [1, 2, 3];
        Assert.Equal("[1,2,3]", BridgeText.Format(bytes));
        Assert.Equal("[1,2,3]", Laniakea.Bridge.Values.Format(bytes));
        Assert.True(BridgeText.TryParse(typeof(byte[]), "[1,2,3]", out var onMenu));
        Assert.Equal(bytes, onMenu);
        Assert.True(GameParse(typeof(byte[]), "[1,2,3]", out var onGame));
        Assert.Equal(bytes, onGame);
        Assert.True(GameParse(typeof(byte[]), "AQID", out var legacy));
        Assert.Equal(bytes, legacy);

        Assert.Equal("[]", BridgeText.Format(Array.Empty<byte>()));
        var large = Enumerable.Range(0, 1000).Select(i => (byte)i).ToArray();
        Assert.True(GameParse(typeof(byte[]), BridgeText.Format(large), out var big));
        Assert.Equal(large, big);

        var items = new List<WithBytes> { new() { Data = [9, 8] } };
        var fromMenu = BridgeText.Format(items);
        Assert.Contains("[9,8]", fromMenu);
        Assert.True(GameParse(typeof(List<WithBytes>), fromMenu, out var dto));
        Assert.Equal(new byte[] { 9, 8 }, Assert.Single(Assert.IsType<List<WithBytes>>(dto)).Data);
        Assert.True(BridgeText.TryParse(Laniakea.Bridge.Values.Format(items), out List<WithBytes> back));
        Assert.Equal(new byte[] { 9, 8 }, back[0].Data);
    }

    // N29: sets cross the bridge as arrays and are read back as sets.
    [Fact]
    public void Sets_cross_the_bridge()
    {
        var set = new HashSet<int> { 1, 2 };
        Assert.True(GameParse(typeof(HashSet<int>), BridgeText.Format(set), out var onGame));
        Assert.Equal(set, Assert.IsType<HashSet<int>>(onGame));
        Assert.True(GameParse(typeof(ISet<int>), "[1,2,2]", out var asInterface));
        Assert.Equal(set, Assert.IsAssignableFrom<ISet<int>>(asInterface));
        Assert.True(BridgeText.TryParse(Laniakea.Bridge.Values.Format(set), out HashSet<int> onMenu));
        Assert.Equal(set, onMenu);

        var items = new List<WithSet> { new() { Tags = ["a", "b"] } };
        Assert.True(GameParse(typeof(List<WithSet>), BridgeText.Format(items), out var dto));
        Assert.Equal(items[0].Tags, Assert.Single(Assert.IsType<List<WithSet>>(dto)).Tags);
    }

    // N12: the menu reads a keybind as "Key:Mode", like the game.
    [Theory]
    [InlineData("F:Toggle", Key.F, BindMode.Toggle)]
    [InlineData("Mouse4:hold", Key.Mouse4, BindMode.Hold)]
    [InlineData("F", Key.F, BindMode.Hold)]
    [InlineData("None:Off", Key.None, BindMode.Off)]
    public void The_menu_reads_a_keybind_as_key_and_mode(string text, Key key, BindMode mode)
    {
        Assert.True(BridgeText.TryParse(typeof(Bind), text, out var value));
        var bind = Assert.IsType<Bind>(value);
        Assert.Equal((key, mode), (bind.Key, bind.Mode));
        Assert.Equal(text.Split(':')[0], LaniakeaBridgeText(bind).Split(':')[0], ignoreCase: true);
    }

    [Theory]
    [InlineData("F:Sometimes")]
    [InlineData("NoSuchKey:Hold")]
    [InlineData("")]
    [InlineData(":Hold")]
    public void The_menu_refuses_a_keybind_it_cant_read(string text) =>
        Assert.False(BridgeText.TryParse(typeof(Bind), text, out _));

    private static string LaniakeaBridgeText(Bind bind) => LaniakeaBridge.Text(bind);

    // A stream whose write waits until it is told to fail, as a pipe write does when nobody reads.
    private sealed class StuckStream : Stream
    {
        public readonly ManualResetEventSlim Entered = new();
        private readonly ManualResetEventSlim _fail = new();
        public void Fail() => _fail.Set();
        public override void Write(byte[] buffer, int offset, int count)
        {
            Entered.Set();
            _fail.Wait();
            throw new IOException("The pipe was closed.");
        }

        public override void Flush() { }
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => 0;
        public override long Position { get => 0; set { } }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }

    // B5: a send thread that outlived the 1 s join frees its queue when its write finally ends.
    [Fact]
    public void A_send_thread_stuck_in_a_write_frees_its_queue_when_it_ends()
    {
        var outgoing = new BufferedLines(16);
        var stream = new StuckStream();
        var writer = new StreamWriter(stream) { AutoFlush = true };
        using var cancel = new CancellationTokenSource();
        var thread = new Thread(() => BridgeServer.Pump(outgoing, writer, () => { }, cancel.Token, null)) { IsBackground = true };
        thread.Start();
        Assert.True(outgoing.TryAdd("first"));
        Assert.True(stream.Entered.Wait(5000, TestContext.Current.CancellationToken));
        cancel.Cancel();
        Assert.False(thread.Join(200)); // still in the write, as after Talk's 1 s join
        stream.Fail();
        Assert.True(thread.Join(5000));
        Assert.False(outgoing.TryAdd("late")); // released, not left behind
    }

    // C2: a game drops a protocol-4 menu that goes silent, and keeps a silent protocol-3 menu.
    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public async Task A_game_drops_a_silent_menu_only_when_the_menu_promised_beats(int protocol, bool dropped)
    {
        var name = $"Silent-{Guid.NewGuid():N}";
        using var server = TestMenuPipe.Open(Wire.PipeName(name));
        using var link = LaniakeaLink.Connect(name);
        // The game side's internal test seam (its internals aren't visible to the tests).
        typeof(LaniakeaLink).GetField("MenuTimeout", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(link, TimeSpan.FromMilliseconds(400));
        var token = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(token).WaitAsync(TimeSpan.FromSeconds(10), token);
        using var reader = new StreamReader(server, leaveOpen: true);
        Assert.StartsWith("hello", await reader.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), token));
        // Not disposed by using: once the game dropped the pipe, the writer's final flush would throw.
        var writer = new StreamWriter(server, leaveOpen: true) { AutoFlush = true };
        await writer.WriteLineAsync(Wire.Line(Wire.Hello, protocol.ToString()));
        await writer.WriteLineAsync(Wire.Line(Wire.Ready));
        Assert.True(SpinWait.SpinUntil(() => link.Connected, TimeSpan.FromSeconds(5)));
        var draining = Task.Run(async () => { while (await reader.ReadLineAsync(token) is not null) { } }, token);

        // The 400 ms limit fires from a timer on the thread pool, which a full parallel test run can
        // keep busy for a while: a drop gets 10 s, and a kept menu is watched for 2 s (5 timeouts).
        var lost = SpinWait.SpinUntil(() => !link.Connected, TimeSpan.FromSeconds(dropped ? 10 : 2));
        Assert.Equal(dropped, lost);
        try { writer.Dispose(); }
        catch (IOException) { } // the pipe is already broken: nothing left to flush to
    }
}
