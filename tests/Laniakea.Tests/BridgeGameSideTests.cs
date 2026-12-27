using System.Collections;
using System.Reflection;
using Laniakea.Bridge;
using Laniakea.Tests.Shared;

namespace Laniakea.Tests;

/// <summary>
/// The game side's per-frame calls against a small fake menu: what they cost and
/// that the cached values follow the menu.
/// </summary>
public sealed class BridgeGameSideTests : IDisposable
{
    private readonly string _name = "gs-" + Guid.NewGuid().ToString("N")[..12];
    private readonly List<IDisposable> _cleanup = [];

    public void Dispose()
    {
        for (var i = _cleanup.Count - 1; i >= 0; i--) _cleanup[i].Dispose();
    }

    private (FakeMenu Menu, LaniakeaLink Link) Connected(params (string Name, string Value)[] settings)
    {
        var menu = new FakeMenu(_name, settings);
        var link = LaniakeaLink.Connect(_name);
        _cleanup.Add(menu);
        _cleanup.Add(link);
        Until(() => link.Connected, link);
        return (menu, link);
    }

    private static void Until(Func<bool> condition, LaniakeaLink link)
    {
        var deadline = Environment.TickCount64 + 10_000;
        while (!condition())
        {
            link.Poll();
            Assert.True(Environment.TickCount64 < deadline, "Timed out.");
            Thread.Sleep(5);
        }
    }

    // Bytes this thread allocated while running the action the given number of times.
    private static long Allocated(int times, Action action)
    {
        action(); // warm up: JIT, the first parse
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < times; i++) action();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Fact]
    public void Reading_a_number_every_frame_allocates_nothing_after_the_first_read()
    {
        var (_, link) = Connected(("Fov", "90"), ("Immortal", "true"), ("Shade", "Blue"));
        const int reads = 10_000;
        var sink = 0f;
        Action[] everyFrame =
        [
            () => sink += link.Get("Fov", 0f),
            () => sink += link.Get("Immortal", false) ? 1 : 0,
            () => sink += (int)link.Get("Shade", BridgeValueParsingTests.Shade.Red),
            () => sink += link.Get<string>("Shade")!.Length,
        ];
        foreach (var read in everyFrame)
        {
            // Warm the same delegate for a full batch so tiered JIT setup is
            // outside the measured steady-state reads.
            _ = Allocated(reads, read);
            Assert.Equal(0, Allocated(reads, read));
        }
        Assert.Equal(2 * (reads + 1) * (90f + 1 + 2 + 4), sink);
    }

    [Fact]
    public void A_handle_reads_without_a_lookup_or_allocation_and_follows_changes()
    {
        var (menu, link) = Connected(("Aim.Fov", "90"));
        var fov = link.Setting("Aim.Fov", 60f);
        Assert.Equal("Aim.Fov", fov.Name);
        Assert.Equal(60f, fov.Fallback);
        Assert.Equal(90f, fov.Value);
        const int reads = 10_000;
        var sink = 0f;
        Action read = () => sink += fov.Value;
        // Warm the same delegate for a full batch so tiered JIT setup is
        // outside the measured steady-state reads, even in an isolated run.
        _ = Allocated(reads, read);
        Assert.Equal(0, Allocated(reads, read));
        Assert.Equal(2 * (reads + 1) * 90f, sink);

        menu.Send(Wire.Set, "Aim.Fov", "75.5");
        Until(() => fov.Value == 75.5f, link);
        Assert.Equal(75.5f, link.Get("Aim.Fov", 0f));
    }

    [Fact]
    public void A_handle_falls_back_when_the_menu_leaves_and_picks_up_the_next_menu()
    {
        var (menu, link) = Connected(("Fov", "90"));
        var fov = link.Setting("Fov", 60f);
        Assert.Equal(90f, fov.Value);

        menu.Dispose();
        Until(() => !link.Connected, link);
        Assert.Equal(60f, fov.Value);

        var next = new FakeMenu(_name, ("Fov", "110"));
        _cleanup.Add(next);
        Until(() => link.Connected, link);
        Assert.Equal(110f, fov.Value);
    }

    [Fact]
    public void Get_follows_a_reconnected_menu()
    {
        var (menu, link) = Connected(("Fov", "90"));
        Assert.Equal(90f, link.Get("Fov", 0f));

        menu.Dispose();
        Until(() => !link.Connected, link);
        Assert.Equal(0f, link.Get("Fov", 0f));

        var next = new FakeMenu(_name, ("Fov", "110"));
        _cleanup.Add(next);
        Until(() => link.Connected, link);
        Assert.Equal(110f, link.Get("Fov", 0f));
    }

    [Fact]
    public void A_value_that_does_not_convert_is_reported_once_and_then_costs_nothing()
    {
        var (_, link) = Connected(("Fov", "wide"));
        var logged = new List<string>();
        link.Log += logged.Add;
        var fov = link.Setting("Fov", 60f);
        Assert.Equal(60f, fov.Value);
        Assert.Equal(7f, link.Get("Fov", 7f));
        var sink = 0f;
        Assert.Equal(0, Allocated(1_000, () => sink += fov.Value + link.Get("Fov", 0f)));
        link.Poll();
        // Once per setting and type, whichever call met it first.
        Assert.Single(logged, line => line.Contains("doesn't convert to Single"));
    }

    [Fact]
    public void A_missing_setting_is_reported_once_and_repeated_reads_allocate_nothing()
    {
        var (_, link) = Connected(("Fov", "90"));
        var logged = new List<string>();
        link.Log += logged.Add;
        var sink = 0f;
        Assert.Equal(0, Allocated(1_000, () => sink += link.Get("Fob", 1f)));
        var handle = link.Setting("Fob", 2f);
        Assert.Equal(0, Allocated(1_000, () => sink += handle.Value));
        // Poll has a time budget; wait until it has drained past all the tested reads.
        link.Get("LogBarrier", 0f);
        Until(() => logged.Any(line => line.Contains("Get(\"LogBarrier\")")), link);
        var warning = Assert.Single(logged, line => line.Contains("\"Fob\"") && line.Contains("no setting with that name"));
        Assert.Contains("Fov", warning); // the closest name, for the typo
    }

    [Fact]
    public void A_list_is_a_new_copy_on_every_read_so_changing_it_changes_nothing_else()
    {
        var (_, link) = Connected(("Friends", "[\"A\",\"B\"]"));
        var first = link.Get<List<string>>("Friends")!;
        first.Add("C");
        Assert.Equal(new[] { "A", "B" }, link.Get<List<string>>("Friends")!);
    }

    public sealed class PartyMember
    {
        public string Name = "";
    }

    [Fact]
    public void A_collection_handle_returns_a_fresh_copy_of_lists_arrays_and_nested_dtos()
    {
        var (_, link) = Connected(("Party", "[{\"Name\":\"A\"}]"), ("Slots", "[1,2]"));
        var party = link.Setting<List<PartyMember>>("Party");
        var first = Assert.IsType<List<PartyMember>>(party.Value);
        first[0].Name = "Changed locally";
        first.Add(new PartyMember { Name = "B" });
        Assert.Equal("A", Assert.Single(party.Value).Name);

        var slots = link.Setting<int[]>("Slots");
        var local = slots.Value;
        local[0] = 9;
        Assert.Equal(new[] { 1, 2 }, slots.Value);
    }

    public struct MemberStats
    {
        public List<int> Scores;
    }

    [Fact]
    public void Collection_reads_do_not_share_mutable_state_inside_struct_items()
    {
        const string item = "{\"Scores\":[1]}";
        var (_, link) = Connected(("Party", "[" + item + "]"), ("One", item));
        var party = link.Setting<List<MemberStats>>("Party");
        var viaGet = link.Get<List<MemberStats>>("Party");

        viaGet[0].Scores.Add(2);
        Assert.Equal(1, Assert.Single(link.Get<List<MemberStats>>("Party")[0].Scores));
        party.Value[0].Scores.Add(3);
        Assert.Equal(1, Assert.Single(party.Value[0].Scores));

        // DTOs are supported inside collections, not as standalone scalar text.
        var fallback = new MemberStats { Scores = [99] };
        Assert.Same(fallback.Scores, link.Get("One", fallback).Scores);
        Assert.Same(fallback.Scores, link.Setting("One", fallback).Value.Scores);
    }

    [Fact]
    public void A_collection_handle_distinguishes_a_published_null_from_its_fallback()
    {
        var (_, link) = Connected(("Party", "null"));
        var fallback = new List<string> { "Fallback" };
        Assert.Null(link.Setting<List<string>?>("Party", fallback).Value);
        Assert.Same(fallback, link.Setting("Unknown", fallback).Value);
    }

    [Fact]
    public void Polling_with_nothing_to_do_allocates_nothing()
    {
        var (_, link) = Connected(("Fov", "90"));
        link.Poll();
        Assert.Equal(0, Allocated(10_000, link.Poll));
    }

    [Fact]
    public void Publishing_a_number_costs_only_the_line_it_sends()
    {
        var (menu, link) = Connected(("Fov", "90"));
        var count = 1;
        link.Publish("Enemies", count);
        Assert.True(menu.Heard.TryTake(out var line, 5000, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { Wire.Publish, "Enemies", "1" }, line);
        // Under load intermediate telemetry may coalesce. Keep the scalar path cheap.
        var bytes = Allocated(100, () => link.Publish("Enemies", ++count));
        Assert.True(bytes / 100 <= 256, $"{bytes / 100} bytes per Publish");
    }

    private static object Tracking(LaniakeaLink link, string field) =>
        typeof(LaniakeaLink).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(link)!;

    private static string[] Names(LaniakeaLink link, string field) =>
        ((IEnumerable)Tracking(link, field)).Cast<string>().ToArray();

    [Fact]
    public void A_flood_of_unique_settings_and_refusals_is_bounded_on_the_game_side()
    {
        var (menu, link) = Connected(("Anchor", "1"));
        for (var i = 0; i < 10_001; i++) menu.Send(Wire.Set, "S" + i, "1");
        for (var i = 0; i < 10_001; i++) menu.Send(Wire.Refused, "R" + i, "no");
        menu.Send(Wire.Menu, Wire.Open);
        var deadline = Environment.TickCount64 + 10_000;
        while (!link.MenuOpen && Environment.TickCount64 < deadline) Thread.Sleep(5);
        Assert.True(link.MenuOpen, "Timed out waiting for the flood.");

        var values = (IDictionary)Tracking(link, "_values");
        Assert.Equal(1, link.Get("S0", 0));
        Assert.Equal(1, link.Get("S9998", 0));
        Assert.False(values.Contains("S9999"));
        Assert.Equal(10_000, values.Count);
        var warned = Names(link, "_warned");
        Assert.Equal(10_000, warned.Length);
    }

    [Fact]
    public void A_setting_at_capacity_is_only_reported_when_it_is_kept()
    {
        // Fill exactly one slot past capacity during the initial sync, then send
        // an update and one more new name after Ready.
        var settings = Enumerable.Range(0, 10_001)
            .Select(i => ("Entry" + i, "1")).ToArray();
        using var menu = new FakeMenu(_name, settings);
        using var link = LaniakeaLink.Connect(_name);
        var changes = new List<(string Name, string Value)>();
        var logged = new List<string>();
        var visible = false;
        link.Log += logged.Add;
        link.Changed += (name, value) => changes.Add((name, value));
        link.MenuToggled += open => visible = open;
        Until(() => link.Connected, link);

        menu.Send(Wire.Set, "Extra", "3");
        menu.Send(Wire.Set, "Entry0", "2");
        menu.Send(Wire.Menu, Wire.Open);
        Until(() => visible, link); // queued after both setting messages

        Assert.True(link.Connected);
        Assert.Contains("incomplete", link.Problem!);
        Until(() => menu.Heard.Any(fields => fields.Count == 1 && fields[0] == "partial"), link);
        Assert.Equal(("Entry0", "2"), Assert.Single(changes));
        Assert.Equal(2, link.Get<int>("Entry0"));
        Assert.Equal(-1, link.Get("Extra", -1));
        Assert.Single(logged, line => line.Contains("new setting names are ignored."));
    }

    [Fact]
    public void Partial_sync_reports_stale_values_only_for_the_current_connection()
    {
        using var link = LaniakeaLink.Connect(_name);
        using (var menu = new FakeMenu(_name, ("Count", "1")))
        {
            Until(() => link.Connected, link);
            menu.Send("partial");
            Until(() => link.Problem?.Contains("incomplete") == true, link);
            Assert.Equal(1, link.Get("Count", 0));
        }
        Until(() => !link.Connected, link);
        using var next = new FakeMenu(_name, ("Count", "2"));
        Until(() => link.Connected, link);
        Assert.Null(link.Problem);
        Assert.Equal(2, link.Get("Count", 0));
    }

    [Fact]
    public void Asking_for_too_many_missing_settings_is_bounded_on_the_game_side()
    {
        var (_, link) = Connected(("Anchor", "1"));
        for (var i = 0; i < 10_001; i++) link.Get("M" + i, 0);

        Assert.Equal(10_000, Names(link, "_missing").Length);
        Assert.Equal("cap:missing", Assert.Single(Names(link, "_warned")));
    }
}
