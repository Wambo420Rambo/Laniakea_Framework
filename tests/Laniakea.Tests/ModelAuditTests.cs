using System.Text.Json.Nodes;
using Laniakea.Lists;
using Laniakea.Model;

namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class ModelAuditTests
{
    private class BaseSettings
    {
        [Toggle, SavedAs("BaseEnabled")] public bool Enabled;
    }

    private sealed class DerivedSettings : BaseSettings
    {
        [Toggle, SavedAs("DerivedEnabled")] public new bool Enabled;
    }

    [Fact]
    public void Hidden_declarations_have_distinct_ui_ids_and_keep_the_same_member_path()
    {
        var rows = MenuModel.Build(new DerivedSettings()).RowsOf("Enabled");
        Assert.Equal(2, rows.Count);
        Assert.NotEqual(rows[0].ControlId, rows[1].ControlId);
        Assert.NotEqual(rows[0].HotkeyId, rows[1].HotkeyId);
        Assert.Equal(["BaseEnabled", "DerivedEnabled"], rows.Select(row => row.Member!.SavedName));
    }

    [Fact]
    public void Page_presence_is_projected_through_multiple_queued_edits()
    {
        var model = MenuModel.Build(new BaseSettings());
        var queue = new Queue<Action>();
        var pages = new PageList(model, queue.Enqueue);
        pages.Add("Live", _ => { });
        pages.Remove("LIVE");
        pages.Insert(0, "live", _ => { });
        Assert.Throws<ArgumentException>(() => pages.Add("Live", _ => { }));
        while (queue.TryDequeue(out var run)) run();
        Assert.Equal(["live", "Settings"], pages.Names);
    }

    [Fact]
    public void Page_edits_preserve_dispatch_order_with_other_menu_work()
    {
        var queue = new Queue<Action>();
        var pages = new PageList(MenuModel.Build(new BaseSettings()), queue.Enqueue);
        IReadOnlyList<string>? observed = null;
        pages.Add("First", _ => { });
        queue.Enqueue(() => observed = pages.Names);
        pages.Add("Second", _ => { });
        while (queue.TryDequeue(out var run)) run();
        Assert.Equal(["Settings", "First"], observed);
        Assert.Equal(["Settings", "First", "Second"], pages.Names);
    }

    private sealed class CardSettings
    {
        [Section("Card")] public Card Parts = new();
    }

    private sealed class Card
    {
        [Toggle] public bool Include;
    }

    [Fact]
    public void Setting_set_ignores_a_temporarily_missing_card_and_targets_a_replacement()
    {
        var settings = new CardSettings();
        using var menu = LaniakeaMenu.Create(settings);
        var handle = menu.Setting(s => s.Parts.Include);
        settings.Parts = null!;
        handle.Set(true);
        settings.Parts = new();
        handle.Set(true);
        Assert.True(settings.Parts.Include);
    }

    public sealed class Amount
    {
        public int Value;
    }

    public sealed class AmountControl : Control<Amount>
    {
        public override void Draw(ControlContext context, ref Amount value) { }
        public override JsonNode? ToJson(Amount value) =>
            value is null ? null : JsonValue.Create(value.Value < 0 ? "not decodable" : "v" + value.Value);
        public override bool FromJson(JsonNode json, ref Amount value)
        {
            if (json is not JsonValue literal || !literal.TryGetValue<string>(out var text) ||
                text.Length < 2 || text[0] != 'v' || !int.TryParse(text.AsSpan(1), out var number)) return false;
            value = new Amount { Value = number };
            return true;
        }
    }

    public sealed class AmountAttribute(
        [System.Runtime.CompilerServices.CallerLineNumber] int line = 0,
        [System.Runtime.CompilerServices.CallerFilePath] string file = "") : ControlAttribute<AmountControl>(line, file);

    private sealed class CodecSettings
    {
        [Amount] public Amount Current = new() { Value = 1 };
    }

    [Fact]
    public void Custom_reference_codec_round_trips_old_value_undo_redo_and_snapshot()
    {
        var settings = new CodecSettings();
        using var menu = LaniakeaMenu.Create(settings);
        var old = new List<int>();
        var watched = new List<int>();
        menu.Changed += change =>
        {
            if (change.OldValue is not Amount amount) return;
            old.Add(amount.Value);
            amount.Value = 99; // A caller's historical copy must not mutate stored Undo.
        };
        using var watch = menu.Watch(s => s.Current, change => watched.Add(change.Value));
        var original = menu.Snapshot();

        settings.Current.Value = 2;
        menu.Setup.Changes.CheckAndSettle(ChangeReason.User);
        Assert.Equal(1, original.Current.Value);
        Assert.Equal(2, menu.Snapshot().Current.Value);
        Assert.NotNull(menu.Setup.Changes.Undo());
        Assert.Equal(1, settings.Current.Value);
        Assert.NotNull(menu.Setup.Changes.Redo());
        Assert.Equal(2, settings.Current.Value);
        Assert.Equal([1, 2, 1], old);
        Assert.Equal([2, 1, 2], watched);
    }

    [Fact]
    public void Undecodable_custom_state_does_not_create_an_undo_entry_that_invents_a_null()
    {
        var settings = new CodecSettings { Current = new Amount { Value = -1 } };
        using var menu = LaniakeaMenu.Create(settings);
        settings.Current.Value = 2;
        menu.Setup.Changes.CheckAndSettle(ChangeReason.User);
        Assert.Null(menu.Setup.Changes.Undo());
        Assert.Equal(2, settings.Current.Value);
    }

    [Fact]
    public void An_actual_null_custom_state_can_still_be_restored_and_redone()
    {
        var settings = new CodecSettings { Current = null! };
        using var menu = LaniakeaMenu.Create(settings);
        settings.Current = new Amount { Value = 2 };
        menu.Setup.Changes.CheckAndSettle(ChangeReason.User);
        Assert.NotNull(menu.Setup.Changes.Undo());
        Assert.Null(settings.Current);
        Assert.NotNull(menu.Setup.Changes.Redo());
        Assert.Equal(2, Assert.IsType<Amount>(settings.Current).Value);
    }

    public sealed class InPlaceAmountControl : Control<Amount>
    {
        public override void Draw(ControlContext context, ref Amount value) { }
        public override bool FromJson(JsonNode json, ref Amount value)
        {
            if (value is null || json[nameof(Amount.Value)]?.GetValue<int>() is not { } amount || amount < 0) return false;
            value.Value = amount;
            return true;
        }
    }

    public sealed class InPlaceAmountAttribute(
        [System.Runtime.CompilerServices.CallerLineNumber] int line = 0,
        [System.Runtime.CompilerServices.CallerFilePath] string file = "") : ControlAttribute<InPlaceAmountControl>(line, file);

    private sealed class InPlaceCodecSettings
    {
        [InPlaceAmount] public Amount Current = new() { Value = 1 };
    }

    [Fact]
    public void In_place_reference_codec_still_produces_detached_history_and_undo()
    {
        var settings = new InPlaceCodecSettings();
        using var menu = LaniakeaMenu.Create(settings);
        var incumbent = settings.Current;
        var old = new List<int>();
        menu.Changed += change =>
        {
            if (change.OldValue is not Amount amount) return;
            old.Add(amount.Value);
            amount.Value = 99;
        };

        settings.Current.Value = 3;
        menu.Setup.Changes.CheckAndSettle(ChangeReason.User);
        Assert.Equal([1], old);
        Assert.Equal(3, incumbent.Value);
        Assert.NotNull(menu.Setup.Changes.Undo());
        Assert.Same(incumbent, settings.Current);
        Assert.Equal(1, settings.Current.Value);
        Assert.NotNull(menu.Setup.Changes.Redo());
        Assert.Equal(3, settings.Current.Value);
        Assert.Equal([1, 3, 1], old);
    }

    [Fact]
    public void In_place_codec_must_accept_the_generic_seed_before_recording_history()
    {
        var settings = new InPlaceCodecSettings { Current = new Amount { Value = -1 } };
        using var menu = LaniakeaMenu.Create(settings);
        settings.Current.Value = 3;
        menu.Setup.Changes.CheckAndSettle(ChangeReason.User);
        Assert.Null(menu.Setup.Changes.Undo());
        Assert.Equal(3, settings.Current.Value);
    }

    private sealed class ReferenceSettleSettings
    {
        [Amount(OnChange = nameof(Advance))] public Amount Current = new() { Value = 1 };
        [Toggle(OnChange = nameof(Finish))] public bool Relay;
        public int Hooks;

        private void Advance()
        {
            Hooks++;
            Relay = true;
        }

        private void Finish() => Current.Value = 3;
    }

    [Fact]
    public void Settling_reports_a_reference_mutated_twice_without_calling_its_hook_twice()
    {
        var settings = new ReferenceSettleSettings();
        using var menu = LaniakeaMenu.Create(settings);
        var events = new List<(int Before, int After)>();
        var watched = new List<int>();
        menu.Changed += change =>
        {
            if (change.Name == nameof(settings.Current))
                events.Add((Assert.IsType<Amount>(change.OldValue).Value, Assert.IsType<Amount>(change.NewValue).Value));
        };
        using var watch = menu.Watch(s => s.Current, change => watched.Add(change.Value));

        settings.Current.Value = 2;
        menu.Setup.Changes.CheckAndSettle(ChangeReason.User);
        Assert.Equal([(1, 2), (2, 3)], events);
        Assert.Equal([2, 3], watched);
        Assert.Equal(1, settings.Hooks);
        Assert.Equal(3, menu.Snapshot().Current.Value);
    }

    private sealed class ItemSettings
    {
        [Toggle] public bool Enabled;
    }

    private sealed class ListSettings
    {
        [ListOf(typeof(ItemSettings))] public List<ItemSettings> Items = [];
    }

    [Fact]
    public void List_occurrences_bind_to_distinct_ui_ids_after_structural_changes()
    {
        var item = new ItemSettings();
        var settings = new ListSettings { Items = [item, item] };
        var row = MenuModel.Build(settings).RowsOf("Items")[0];
        var source = Assert.IsAssignableFrom<IListItemSource>(row.Control);
        Assert.Equal(2, source.ForSearch(row).Select(entry => entry.Rows[0].ControlId).Distinct().Count());
        settings.Items.Add(new ItemSettings());
        var entries = source.ForSearch(row);
        Assert.Equal(3, entries.Select(entry => entry.Rows[0].ControlId).Distinct().Count());
        Assert.Same(entries[0].Item, entries[1].Item);
    }

    private sealed class NestedListItem
    {
        [ListOf(typeof(ItemSettings))] public List<ItemSettings> Children = [new()];
    }

    private sealed class IndependentListRoots
    {
        [ListOf(typeof(NestedListItem))] public List<NestedListItem> First = [new(), new()];
        [ListOf(typeof(NestedListItem))] public List<NestedListItem> Second = [new()];
    }

    private static IReadOnlyList<ListEntry> Entries(Row row) =>
        Assert.IsAssignableFrom<IListItemSource>(row.Control).ForSearch(row);

    [Fact]
    public void Independent_and_nested_lists_have_distinct_ids_that_follow_items_on_reorder()
    {
        var settings = new IndependentListRoots();
        var model = MenuModel.Build(settings);
        var first = Assert.Single(model.RowsOf(nameof(settings.First)));
        var second = Assert.Single(model.RowsOf(nameof(settings.Second)));
        var original = Entries(first).ToArray();
        var children = original.Concat(Entries(second)).Select(item => Assert.Single(item.Rows)).ToArray();
        Assert.Equal(3, children.Select(row => row.ControlId).Distinct().Count());

        var descendants = children.Select(row => Assert.Single(Assert.Single(Entries(row)).Rows)).ToArray();
        Assert.Equal(3, descendants.Select(row => row.ControlId).Distinct().Count());
        Assert.Equal(3, descendants.Select(row => row.HotkeyId).Distinct().Count());

        (settings.First[0], settings.First[1]) = (settings.First[1], settings.First[0]);
        Assert.Equal(original.Reverse(), Entries(first));
        Assert.Same(descendants[0], Assert.Single(Assert.Single(Entries(children[0])).Rows));
    }

    private sealed class RecursiveItem
    {
        [ListOf(typeof(RecursiveItem))] public List<RecursiveItem> Children = [];
    }

    [Fact]
    public void Recursive_list_shape_is_refused_before_any_item_exists()
    {
        var error = Assert.Throws<InvalidOperationException>(() => MenuModel.Build(new RecursiveItem()));
        Assert.Contains("recursive ListOf item type RecursiveItem", error.ToString());
        Assert.Contains("RecursiveItem.Children", error.Message);
        // The build-local validation scope is released after failure.
        Assert.Single(MenuModel.Build(new ListSettings()).RowsOf("Items"));
    }

    [Fact]
    public void Text_list_enforces_size_and_entry_limits_for_code_and_loaded_values()
    {
        var entries = new List<string> { null!, "ABCDE", "A😀", "third" };
        new TextListControl("", 2, 2).Sanitize(ref entries);
        Assert.Equal(["AB", "A"], entries);
    }
}