using System.Numerics;
using ImGuiNET;
using Laniakea.Bridge;
using Laniakea.Lists;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class ListBridgeSyncTests
{
    public sealed class Item
    {
        [Toggle(Hotkey = Key.F7)] public bool Enabled;
        [Toggle(Hotkey = Key.F9), NotShared] public bool Unshared;
        [Toggle(Hotkey = Key.F10), NotSaved] public bool Transient;
    }

    public sealed class NestedItem
    {
        [Toggle(Hotkey = Key.F8)] public bool Enabled;
    }

    public sealed class Group
    {
        [ListOf(typeof(NestedItem))] public List<NestedItem> Items = [new()];
    }

    public sealed class Settings
    {
        [ListOf(typeof(Item))] public List<Item> Items = [new()];
        [ListOf(typeof(Group))] public List<Group> Groups = [new()];
        [ListOf(typeof(Item))] public List<Item> Mirror = [];
        [Toggle] public bool Marker;
    }

    private sealed class ConnectedMenu : IDisposable
    {
        private readonly nint _context = ImGui.CreateContext();
        public readonly Settings Settings = new();
        public readonly LaniakeaApp<Settings> Menu;
        public readonly LaniakeaLink Link;
        public readonly List<string> WireChanges = [];
        private readonly LaniakeaFrame _frame;
        private Key _pressed;
        private bool _marker;

        public ConnectedMenu(bool mirror = false)
        {
            if (mirror) Settings.Mirror.Add(Settings.Items[0]);
            ImGui.SetCurrentContext(_context);
            var io = ImGui.GetIO();
            io.DisplaySize = new Vector2(1920, 1080);
            io.DeltaTime = 1f / 60f;
            unsafe { io.NativePtr->IniFilename = null; }
            var name = "list-sync-" + Guid.NewGuid().ToString("N");
            Menu = LaniakeaMenu.Create(Settings, new LaniakeaOptions
            {
                Title = name, ThemePage = false, ConfigsPage = false,
                AutoSave = false, ErrorDialog = ErrorDialog.Never,
                BindsWhileMenuOpen = true, KeysOnlyWhenTargetFocused = false, CloseWhenTargetExits = false,
            });
            var bridge = Menu.OpenBridge(name);
            bridge.CloseWhenGameExits = false;
            _frame = Menu.Attach(new FakeBackend());
            Fonts.UseBuiltIn();
            Menu.Visible = true;
            Menu.Setup.Context.IsKeyDown = key => _pressed != Key.None && key == _pressed;
            Link = LaniakeaLink.Connect(name);
            Link.Changed += (setting, _) => WireChanges.Add(setting);
            try { Until(() => bridge.Connected && Link.Connected); }
            catch
            {
                // A failed connection must not keep the app's single-process claim
                // or an ImGui context alive for all the tests that follow.
                Dispose();
                throw;
            }
        }

        public Row Row(string name) => Assert.Single(Menu.Setup.Model.RowsOf(name));

        public void Frame()
        {
            ImGui.NewFrame();
            _frame.Draw();
            ImGui.Render();
            _frame.CompleteFrame();
            Link.Poll();
        }

        public void Open<T>(Row row)
        {
            var list = Assert.IsType<ListControl<T>>(row.Control);
            Frame(); // Ensure unopened list items have their rows built.
            list.OpenAll();
            Frame();
            Frame(); // Dynamic rows join the runtime tracker on the next frame.
        }

        public void Tap(Key key)
        {
            _pressed = key;
            Frame();
            _pressed = Key.None;
            Frame();
        }

        // A later unrelated scalar is a FIFO barrier. This is stronger than
        // sleeping and checking whether the awaited list happened to arrive.
        public void SyncBarrier()
        {
            _marker = !_marker;
            Menu.Set(s => s.Marker, _marker);
            Until(() => Link.Get("Marker", !_marker) == _marker);
            Frame();
        }

        private void Until(Func<bool> done)
        {
            var end = Environment.TickCount64 + 5000;
            while (!done())
            {
                Assert.True(Environment.TickCount64 < end, Menu.Error?.ToString() ?? Link.Problem ?? "Bridge timed out.");
                Frame();
                Thread.Sleep(10);
            }
        }

        public void Dispose()
        {
            Link.Dispose();
            Menu.Dispose();
            ImGui.DestroyContext(_context);
        }
    }

    [Fact]
    public void List_item_live_edit_undo_redo_and_structure_reach_the_connected_peer()
    {
        using var connected = new ConnectedMenu();
        var menu = connected.Menu;
        connected.Open<Item>(connected.Row(nameof(Settings.Items)));
        Assert.False(Assert.Single(connected.Link.Get<List<Item>>("Items")).Enabled);
        var events = new List<(string, ChangeReason)>();
        menu.Changed += c => events.Add((c.Name, c.Reason));

        connected.Tap(Key.F7);
        Assert.True(connected.Settings.Items[0].Enabled);
        connected.SyncBarrier();
        Assert.True(Assert.Single(connected.Link.Get<List<Item>>("Items")).Enabled);
        Assert.Equal([("Enabled", ChangeReason.User), ("Marker", ChangeReason.Code)], events);
        Assert.DoesNotContain("Groups", connected.WireChanges);

        Assert.NotNull(menu.Setup.Changes.Undo());
        connected.SyncBarrier();
        Assert.False(Assert.Single(connected.Link.Get<List<Item>>("Items")).Enabled);

        Assert.NotNull(menu.Setup.Changes.Redo());
        connected.SyncBarrier();
        Assert.True(Assert.Single(connected.Link.Get<List<Item>>("Items")).Enabled);

        menu.Set(s => s.Items.Add(new Item()));
        connected.SyncBarrier();
        Assert.Equal([true, false], connected.Link.Get<List<Item>>("Items").Select(item => item.Enabled));
    }

    [Fact]
    public void Editing_a_nested_list_item_publishes_only_its_outer_shared_list()
    {
        using var connected = new ConnectedMenu();
        var outer = connected.Row(nameof(Settings.Groups));
        connected.Open<Group>(outer);
        var group = Assert.Single(Assert.IsAssignableFrom<IListItemSource>(outer.Control).ItemRows);
        connected.Open<NestedItem>(group);
        Assert.False(Assert.Single(Assert.Single(connected.Link.Get<List<Group>>("Groups")).Items).Enabled);

        connected.Tap(Key.F8);
        Assert.True(connected.Settings.Groups[0].Items[0].Enabled);
        connected.SyncBarrier();

        Assert.True(Assert.Single(Assert.Single(connected.Link.Get<List<Group>>("Groups")).Items).Enabled);
        Assert.DoesNotContain("Items", connected.WireChanges);
    }

    [Fact]
    public void A_snapshot_refresh_keeps_the_same_item_in_two_lists_in_sync()
    {
        using var connected = new ConnectedMenu(mirror: true);
        connected.Open<Item>(connected.Row(nameof(Settings.Items)));
        var earlier = connected.Menu.Snapshot();
        connected.Tap(Key.F7); // The earlier reader forces a new full snapshot.
        Assert.True(connected.Settings.Items[0].Enabled);
        connected.Tap(Key.F7); // Nobody read the next snapshot; only dirty rows are copied.
        Assert.False(connected.Settings.Items[0].Enabled);

        var latest = connected.Menu.Snapshot();
        Assert.False(Assert.Single(latest.Items).Enabled);
        Assert.False(Assert.Single(latest.Mirror).Enabled);
        Assert.False(Assert.Single(earlier.Mirror).Enabled);
    }

    [Fact]
    public void An_excluded_item_edit_or_hotkey_rebind_is_not_a_bridge_list_edit()
    {
        using var connected = new ConnectedMenu();
        var root = connected.Row(nameof(Settings.Items));
        connected.Open<Item>(root);

        connected.Tap(Key.F9);
        connected.Tap(Key.F10);
        Assert.True(connected.Settings.Items[0].Unshared);
        Assert.True(connected.Settings.Items[0].Transient);

        var enabled = Assert.Single(Assert.IsAssignableFrom<IListItemSource>(root.Control).ItemRows,
            row => row.Member!.Name == nameof(Item.Enabled));
        enabled.Hotkey!.Key = Key.F11;
        connected.Menu.Setup.Changes.CheckAndSettle(ChangeReason.User, [enabled]);
        connected.SyncBarrier();

        Assert.DoesNotContain("Items", connected.WireChanges);
        Assert.DoesNotContain("Groups", connected.WireChanges);
    }
}
