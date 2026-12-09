using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Tests;

/// <summary>Buttons, labels, separators, conditions, options cogs, tabs and descriptions.</summary>
public sealed class RowFeaturesTests
{
    private sealed class Sample
    {
        public int Clicks;

        [Page("Main")]
        [Tab("First")]
        [Section("Card")]
        [Toggle(Description = "Turns it all on.")] public bool Enabled = true;
        [Slider(0, 10, EnableIf = nameof(Enabled))] public float Speed = 5;
        [Slider(0, 10, ShowIf = "!" + nameof(Enabled))] public float Idle = 1;
        [Toggle] public bool Boxes;
        [Dropdown("A", "B", OptionsOf = nameof(Boxes))] public int BoxStyle;
        [Separator("More")]
        [Label] public string Status => "Ready";
        [Progress(0, 1, Format = "0%")] public float Done = 0.5f;
        [Button("Press")] public void Press() => Clicks++;
        [Button("Labelled", Label = "Action")] public void Other() { }

        [Tab("Second")]
        [Section("Other card", ShowIf = nameof(Enabled))]
        [Toggle] public bool Later;
    }

    private static readonly Sample Settings = new();
    private static readonly MenuModel Model = MenuModel.Build(Settings);
    private static Page Page => Model.Pages[0];
    private static Row Row(string name) => Model.AllRows.Single(r => r.Member?.Name == name);

    [Fact]
    public void Tabs_split_the_cards()
    {
        Assert.Equal(["First", "Second"], Page.Tabs);
        Assert.Equal(["Card"], Page.On("First").Select(s => s.Title));
        Assert.Equal(["Other card"], Page.On("Second").Select(s => s.Title));
        Assert.Equal(["Card"], Page.On(null).Select(s => s.Title)); // the first tab by default
    }

    [Fact]
    public void Options_move_under_their_row_and_show_only_while_open()
    {
        var boxes = Row(nameof(Sample.Boxes));
        var style = Row(nameof(Sample.BoxStyle));
        Assert.Same(boxes, style.Parent);
        Assert.DoesNotContain(style, Page.Sections[0].Rows);
        Assert.Contains(style, Page.Sections[0].AllRows);

        Assert.False(style.Visible);
        boxes.Expanded = true;
        Assert.True(style.Visible);
        boxes.Expanded = false;
    }

    [Fact]
    public void Conditions_follow_the_bool()
    {
        var speed = Row(nameof(Sample.Speed));
        var idle = Row(nameof(Sample.Idle));
        var section = Page.Sections[1];
        var settings = Settings;

        settings.Enabled = true;
        Assert.True(speed.Enabled);
        Assert.False(idle.Visible);
        Assert.True(section.Visible);

        settings.Enabled = false;
        Assert.False(speed.Enabled);
        Assert.True(idle.Visible);
        Assert.False(section.Visible);
        settings.Enabled = true;
    }

    [Fact]
    public void Buttons_labels_bars_and_lines_are_not_saved()
    {
        var unsaved = Model.AllRows.Where(r => !r.Saved).Select(r => r.Member?.Name ?? "line").ToList();
        Assert.Equal(["line", nameof(Sample.Status), nameof(Sample.Done), nameof(Sample.Press), nameof(Sample.Other)], unsaved);

        var json = SettingsJson.Write(Model.AllRows);
        Assert.False(json.ContainsKey(nameof(Sample.Status)));
        Assert.True(json.ContainsKey(nameof(Sample.BoxStyle))); // options are saved like any row
    }

    [Fact]
    public void A_button_without_a_label_fills_the_row_and_calls_its_method()
    {
        Assert.True(Row(nameof(Sample.Press)).Control.Wide);
        Assert.False(Row(nameof(Sample.Other)).Control.Wide);
        Row(nameof(Sample.Press)).Member!.Invoke();
        Assert.Equal(1, Settings.Clicks);
    }

    [Fact]
    public void Descriptions_are_kept_and_searched()
    {
        Assert.Equal("Turns it all on.", Row(nameof(Sample.Enabled)).Description);
        var results = new SearchIndex(Model).Find("all on");
        Assert.Equal(nameof(Sample.Enabled), Assert.Single(results).Row!.Member!.Name);

        // An options row is hidden while its cog is closed, so open it first.
        var boxes = Row(nameof(Sample.Boxes));
        boxes.Expanded = true;
        Assert.Contains(new SearchIndex(Model).Find("box style"), r => r.Row?.Member?.Name == nameof(Sample.BoxStyle));
        boxes.Expanded = false;
    }

    // ── Mistakes ────────────────────────────────────────────────────────

    private sealed class UnknownCondition { [Toggle(ShowIf = "Nope")] public bool A; }
    private sealed class NotBool { public int Count; [Toggle(EnableIf = nameof(Count))] public bool A; }
    private sealed class UnknownParent { [Toggle(OptionsOf = "Nope")] public bool A; }
    private sealed class Nested { [Toggle] public bool A; [Toggle(OptionsOf = nameof(A))] public bool B; [Toggle(OptionsOf = nameof(B))] public bool C; }
    private sealed class ButtonWithArgument { [Button] public void Go(int times) { } }
    private sealed class ToggleOnGetter { [Toggle] public bool A => true; }
    private sealed class DuplicateTab { [Page("P")][Tab("T")][Section("S")][Toggle] public bool A; [Tab("T")][Section("S2")][Toggle] public bool B; }

    [Theory]
    [InlineData(typeof(UnknownCondition), "ShowIf")]
    [InlineData(typeof(NotBool), "needs a bool")]
    [InlineData(typeof(UnknownParent), "OptionsOf")]
    [InlineData(typeof(Nested), "option")]
    [InlineData(typeof(ButtonWithArgument), "no parameters")]
    [InlineData(typeof(ToggleOnGetter), "has no setter")]
    [InlineData(typeof(DuplicateTab), "already has a tab")]
    public void Mistakes_stop_at_start_up(Type type, string message)
    {
        var error = Assert.Throws<InvalidOperationException>(() => MenuModel.Build(Activator.CreateInstance(type, true)!));
        Assert.Contains(message, error.Message);
    }
}
