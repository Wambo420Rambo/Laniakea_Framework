using ImGuiNET;
using Laniakea.Host;
using Laniakea.Model;
using Laniakea.Overlay;

namespace Laniakea.Tests;

/// <summary>
/// The small Win32 wrappers that had no test. The logic runs everywhere; the
/// parts that need Windows itself are skipped elsewhere.
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class Win32WrapperTests
{
    [Theory]
    [InlineData(0x41, ImGuiKey.A)]
    [InlineData(0x5A, ImGuiKey.Z)]
    [InlineData(0x30, ImGuiKey._0)]
    [InlineData(0x39, ImGuiKey._9)]
    [InlineData(0x70, ImGuiKey.F1)]
    [InlineData(0x87, ImGuiKey.F24)]
    [InlineData(0x60, ImGuiKey.Keypad0)]
    [InlineData(0x1B, ImGuiKey.Escape)]
    [InlineData(0xA3, ImGuiKey.RightCtrl)]
    [InlineData(0x07, ImGuiKey.None)]
    [InlineData(0xFF, ImGuiKey.None)]
    public void Virtual_keys_map_to_ImGui_keys(int vk, ImGuiKey expected) => Assert.Equal(expected, KeyMap.Of(vk));

    [Fact]
    public void No_two_virtual_keys_share_an_ImGui_key()
    {
        var mapped = Enumerable.Range(0, 256).Select(KeyMap.Of).Where(key => key != ImGuiKey.None).ToList();
        Assert.Equal(mapped.Count, mapped.Distinct().Count());
    }

    private static Row MakeRow(string name) => new(name, null, new SeparatorControl(""), name);

    private static List<(Row, SettingChange)> Change(Row row, object? old) =>
        [(row, new SettingChange(row.Label, old, null, ChangeReason.User))];

    [Fact]
    public void Undo_merges_quick_changes_to_one_row_and_keeps_the_first_value()
    {
        var history = new UndoHistory();
        var row = MakeRow("Fov");
        history.Record(Change(row, 1), now: 0);
        history.Record(Change(row, 2), now: 500);
        history.Record(Change(row, 3), now: 1400);
        Assert.Equal(1, history.Count);
        history.Record(Change(row, 4), now: 2500);
        Assert.Equal(2, history.Count);
        Assert.Equal(4, history.Pop()!.Before[0]);
        Assert.Equal(1, history.Pop()!.Before[0]);
        Assert.Null(history.Pop());
    }

    [Fact]
    public void Undo_keeps_only_the_newest_entries()
    {
        var history = new UndoHistory();
        for (var i = 0; i < UndoHistory.Capacity + 10; i++)
            history.Record(Change(MakeRow("R" + i), i), now: i * 5000L);
        Assert.Equal(UndoHistory.Capacity, history.Count);
        Assert.Equal(UndoHistory.Capacity + 9, history.Pop()!.Before[0]);
        history.Clear();
        Assert.Equal(0, history.Count);
    }

    private static Mutex? ClaimElsewhere(string title) => ClaimElsewhere(title, null);

    private static Mutex? ClaimElsewhere(string title, RuntimeIdentity? identity)
    {
        Mutex? claimed = null;
        var thread = new Thread(() => claimed = identity is null ? SingleInstance.TryClaim(title) : SingleInstance.TryClaim(title, identity));
        thread.Start();
        thread.Join();
        return claimed;
    }

    [Fact]
    public void A_second_copy_of_the_same_app_is_refused_until_the_first_closes()
    {
        var title = "single-" + Guid.NewGuid().ToString("N");
        var first = SingleInstance.TryClaim(title);
        Assert.NotNull(first);
        try
        {
            using var other = SingleInstance.TryClaim(title + "-other");
            Assert.NotNull(other);
            // Named mutexes are per thread owned; claim from another thread like a second process would.
            Assert.Null(ClaimElsewhere(title));
        }
        finally
        {
            first!.ReleaseMutex();
            first.Dispose();
        }

        using var again = ClaimElsewhere(title);
        Assert.NotNull(again);
    }

    [Fact]
    public void The_instance_key_keeps_the_lock_stable_across_titles()
    {
        var identity = new RuntimeIdentity { InstanceKey = "key-" + Guid.NewGuid().ToString("N") };
        var first = SingleInstance.TryClaim("first-" + Guid.NewGuid().ToString("N"), identity);
        Assert.NotNull(first);
        try
        {
            Assert.Null(ClaimElsewhere("second-" + Guid.NewGuid().ToString("N"), identity));
            using var other = SingleInstance.TryClaim("other", new RuntimeIdentity { InstanceKey = "other-" + Guid.NewGuid().ToString("N") });
            Assert.NotNull(other);
        }
        finally
        {
            first!.ReleaseMutex();
            first.Dispose();
        }
    }

    [Fact]
    [Trait(TestCategories.Name, TestCategories.Desktop)]
    public void The_clipboard_round_trips_unicode_text()
    {
        TestCategories.RequireDesktop();
        var before = Clipboard.GetText();
        try
        {
            const string Text = "Laniakea é中\U0001F600 tab\tline\nend";
            Assert.True(Clipboard.TrySetText(Text), "Writing the Windows clipboard failed.");
            Assert.True(DesktopProbe.WaitFor(() => Clipboard.GetText() == Text), "Reading the Unicode clipboard text failed.");
            Assert.True(Clipboard.TrySetText(""), "Clearing the Windows clipboard failed.");
            Assert.True(DesktopProbe.WaitFor(() => Clipboard.GetText() == ""), "Reading the cleared clipboard failed.");
        }
        finally
        {
            Clipboard.SetText(before);
        }
    }

    [Fact]
    public void The_wave_output_opens_plays_and_closes_without_a_sound_device_error()
    {
        TestCategories.RequireWindows();
        using var output = new Laniakea.Audio.WaveOutput();
        output.Start(new short[4800], channels: 1, rate: 48000, gain: 1f);
        Thread.Sleep(50);
        output.Collect();
        output.StopAll();
    }
}
