using System.Reflection;
using Laniakea.Configs;
using Laniakea.Host;
using Laniakea.Lists;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class ListRuntimeIntegrationTests
{
    private sealed class Item
    {
        [Toggle(Hotkey = Key.F7, OnChange = nameof(CountToggle))] public bool Enabled;
        [Slider(0, 100)] public int Amount;
        public int Toggles;

        private void CountToggle() => Toggles++;
    }

    private sealed class SingleList
    {
        [ListOf(typeof(Item))] public List<Item> Items = [new()];
    }

    private sealed class NestedList
    {
        [ListOf(typeof(SingleList))] public List<SingleList> Groups = [new()];
    }

    private static LaniakeaOptions Options() => new()
    {
        AutoSave = false, ConfigsPage = false, ThemePage = false, MenuParts = MenuParts.None,
    };

    private static MenuRuntime MakeRuntime<T>(LaniakeaApp<T> app, LaniakeaOptions options) where T : class =>
        new(app.Setup, options, new SettingsFile(app.Setup.Model, null, null), new FakeBackend());

    private static IReadOnlyList<ListEntry> Entries(Row row) =>
        Assert.IsAssignableFrom<IListItemSource>(row.Control).ForSearch(row);

    // Drive the real frame phases without a foreground window, keyboard or renderer.
    private static void Call(MenuRuntime runtime, string method, params object?[] args) =>
        typeof(MenuRuntime).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(runtime, args);

    private static void Report(MenuRuntime runtime, Row row)
    {
        Call(runtime, "MarkEdited", row);
        Call(runtime, "ReportEdits");
    }

    [Fact]
    public void One_hotkey_actuates_a_repeated_object_once_without_skipping_other_items()
    {
        var repeated = new Item();
        var separate = new Item();
        var settings = new SingleList { Items = [repeated, repeated, separate] };
        var options = Options();
        using var app = LaniakeaMenu.Create(settings, options);
        var runtime = MakeRuntime(app, options);
        var list = Assert.Single(app.Setup.Model.RowsOf(nameof(settings.Items)));
        var rows = Entries(list).Select(item => item.Rows.Single(row => row.Member!.Name == nameof(Item.Enabled))).ToArray();
        Assert.Equal(3, rows.Select(row => row.ControlId).Distinct().Count());
        Call(runtime, "SyncListRows");

        runtime.Context.IsKeyDown = key => key == Key.F7;
        Call(runtime, "TickHotkeys");

        Assert.True(repeated.Enabled);
        Assert.True(separate.Enabled);
    }

    [Fact]
    public void A_nested_list_leaf_is_tracked_for_hooks_and_undo()
    {
        var settings = new NestedList();
        var options = Options();
        using var app = LaniakeaMenu.Create(settings, options);
        var runtime = MakeRuntime(app, options);
        var root = Assert.Single(app.Setup.Model.RowsOf(nameof(settings.Groups)));
        var nested = Assert.Single(Assert.Single(Entries(root)).Rows);
        var leaf = Assert.Single(Assert.Single(Entries(nested)).Rows, row => row.Member!.Name == nameof(Item.Enabled));
        Call(runtime, "SyncListRows");

        var item = settings.Groups[0].Items[0];
        item.Enabled = true;
        Report(runtime, leaf);

        Assert.Equal(1, item.Toggles);
        Assert.NotNull(app.Setup.Changes.Undo());
        Assert.False(settings.Groups[0].Items[0].Enabled);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Undoing_a_config_replacement_restores_the_live_list_not_a_stale_parent(bool clipboard)
    {
        var settings = new SingleList();
        var options = Options();
        using var app = LaniakeaMenu.Create(settings, options);
        var runtime = MakeRuntime(app, options);
        var root = Assert.Single(app.Setup.Model.RowsOf(nameof(settings.Items)));
        var leaf = Assert.Single(Assert.Single(Entries(root)).Rows, row => row.Member!.Name == nameof(Item.Amount));
        Call(runtime, "SyncListRows");

        settings.Items[0].Amount = 25;
        Report(runtime, leaf);
        var events = new List<SettingChange>();
        app.Changed += events.Add;
        var changes = app.Setup.Changes;
        var before = changes.History.Count;
        const string replacement = """{"version":1,"settings":{"Items":[{"Amount":50}]}}""";
        if (clipboard)
            Assert.True(app.Config.FromCode(replacement).Applied);
        else
            Assert.Null(new ConfigStore(() => app.Setup.Model.AllRows, "unused", changes).Apply(replacement));

        Assert.Equal(50, Assert.Single(settings.Items).Amount);
        Assert.Equal(before + 1, changes.History.Count);
        var changed = Assert.Single(events);
        Assert.Equal(ChangeReason.Config, changed.Reason);
        Assert.Equal(25, Assert.Single(Assert.IsType<List<Item>>(changed.OldValue)).Amount);
        Assert.NotNull(changes.Undo());
        Assert.Equal(25, Assert.Single(settings.Items).Amount);
        Assert.NotNull(changes.Redo());
        Assert.Equal(50, Assert.Single(settings.Items).Amount);
    }

    [Fact]
    public void A_reattached_item_can_redo_an_earlier_value_edit_after_its_rows_are_rebuilt()
    {
        var settings = new SingleList();
        var options = Options();
        using var app = LaniakeaMenu.Create(settings, options);
        var runtime = MakeRuntime(app, options);
        var root = Assert.Single(app.Setup.Model.RowsOf(nameof(settings.Items)));
        var item = settings.Items[0];
        var oldRow = Assert.Single(Assert.Single(Entries(root)).Rows, row => row.Member!.Name == nameof(Item.Amount));
        Call(runtime, "SyncListRows");

        item.Amount = 25;
        Report(runtime, oldRow);
        settings.Items.Clear();
        Report(runtime, root);
        Assert.Empty(Entries(root));
        Call(runtime, "SyncListRows");

        var changes = app.Setup.Changes;
        Assert.NotNull(changes.Undo());
        Assert.Same(item, Assert.Single(settings.Items));
        var newRow = Assert.Single(Assert.Single(Entries(root)).Rows, row => row.Member!.Name == nameof(Item.Amount));
        Assert.NotSame(oldRow, newRow);
        Call(runtime, "SyncListRows");

        Assert.NotNull(changes.Undo());
        Assert.Equal(0, Assert.Single(settings.Items).Amount);
        Assert.NotNull(changes.Redo());
        Assert.Equal(25, Assert.Single(settings.Items).Amount);
        Assert.NotNull(changes.Redo());
        Assert.Empty(settings.Items);
    }

    [Fact]
    public void Undoing_a_list_add_preserves_the_previous_item_edit_and_its_own_undo()
    {
        var settings = new SingleList();
        var options = Options();
        using var app = LaniakeaMenu.Create(settings, options);
        var runtime = MakeRuntime(app, options);
        var root = Assert.Single(app.Setup.Model.RowsOf(nameof(settings.Items)));
        var leaf = Assert.Single(Assert.Single(Entries(root)).Rows, row => row.Member!.Name == nameof(Item.Amount));
        Call(runtime, "SyncListRows");

        var original = settings.Items[0];
        original.Amount = 25;
        Report(runtime, leaf);
        var added = new Item { Amount = 55 };
        settings.Items.Add(added);
        Report(runtime, root);

        var changes = app.Setup.Changes;
        Assert.NotNull(changes.Undo());
        Assert.Equal(25, Assert.Single(settings.Items).Amount);
        Assert.Same(original, settings.Items[0]);
        Assert.NotNull(changes.Undo());
        Assert.Equal(0, Assert.Single(settings.Items).Amount);
        Assert.NotNull(changes.Redo());
        Assert.Equal(25, Assert.Single(settings.Items).Amount);
        Assert.NotNull(changes.Redo());
        Assert.Equal([25, 55], settings.Items.Select(item => item.Amount));
        Assert.Same(added, settings.Items[1]);
    }
}
