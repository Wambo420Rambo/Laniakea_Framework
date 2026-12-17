using System.Numerics;
using ImGuiNET;
using Laniakea.Lists;
using Laniakea.Model;
using Laniakea.Rendering;
using Laniakea.Shell;

namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class NestedListSearchTests
{
    private sealed class Atlas
    {
        [Page("Home"), Toggle] public bool Welcome;
        [Page("Atlas"), Tab("Layers"), Section("Terrain")]
        [ListOf(typeof(Route))] public List<Route> Routes = [new()];
    }

    private sealed class Route
    {
        public string Name = "North route";
        public bool ShowStops = true;
        [ListOf(typeof(Stop), ShowIf = nameof(ShowStops))] public List<Stop> Stops = [new()];
    }

    private sealed class Stop
    {
        public string Name = "High pass";
        [Toggle(Label = "Track markers")] public bool Track;
        [ListOf(typeof(Marker), OptionsOf = nameof(Track))] public List<Marker> Markers = [new()];
    }

    private sealed class Marker
    {
        public string Name = "Final checkpoint";
        [Toggle(Label = "Beacon signal")] public bool Beacon;
    }

    private static IReadOnlyList<ListEntry> Entries(Row row) => ((IListItemSource)row.Control).ForSearch(row);

    [Fact]
    public void Recursively_indexes_titles_and_revalidates_ancestors_and_nested_items()
    {
        var settings = new Atlas();
        var context = new Host.LaniakeaContext();
        var index = new SearchIndex(MenuModel.Build(settings), context);
        var hit = Assert.Single(index.Find("Final checkpoint"));
        Assert.Equal("Beacon signal", hit.Title);
        Assert.Equal("Atlas · North route · High pass · Final checkpoint", hit.Location(context));
        Assert.Contains(index.Find("North route"), r => r.Row == hit.Row);

        var route = settings.Routes[0];
        route.ShowStops = false;
        Assert.Empty(index.Find("Final checkpoint"));
        route.ShowStops = true;
        Assert.Same(hit.Row, Assert.Single(index.Find("Final checkpoint")).Row);

        var markers = route.Stops[0].Markers;
        markers[0].Name = "Lookout";
        Assert.Empty(index.Find("Final checkpoint"));
        var renamed = index.Find("Lookout");
        Assert.Same(hit.Row, Assert.Single(renamed).Row);
        Assert.Same(renamed, index.Find("Lookout"));
        for (var i = 0; i < 10; i++) index.Find("Lookout");
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) index.Find("Lookout");
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - allocatedBefore);

        markers.Insert(0, new Marker { Name = "Lookout second" });
        var after = index.Find("Lookout");
        Assert.Same(hit.Row, after[SearchBox.RetainSelection(renamed, 0, after)].Row);
        markers.RemoveAt(1);
        Assert.DoesNotContain(index.Find("Lookout"), r => r.Row == hit.Row);

        settings.Routes.Insert(0, null!);
        Assert.Empty(index.Find("Lookout"));
        Assert.Null(settings.Routes[0]); // searching never repairs item data
        settings.Routes.RemoveAt(0);
        Assert.Single(index.Find("Lookout"));
    }

    private class BranchItem { public string Name = ""; }

    private sealed class Branch : BranchItem
    {
        [Toggle(Label = "Trail switch")] public bool Open;
        [ListOf(typeof(BranchItem))] public List<BranchItem> Children = [];
    }

    private sealed class Trail
    {
        [ListOf(typeof(BranchItem))] public List<BranchItem> Branches = [];
    }

    [Fact]
    public void Runtime_subtypes_do_not_extend_search_past_the_supported_editor_depth()
    {
        var root = new Branch { Name = "Trail level 1" };
        var current = root;
        for (var level = 2; level <= 18; level++)
        {
            var next = new Branch { Name = $"Trail level {level}" };
            current.Children.Add(next);
            current = next;
        }
        var index = new SearchIndex(MenuModel.Build(new Trail { Branches = [root] }), new Host.LaniakeaContext());
        Assert.Contains(index.Find("Trail level 16"), hit => hit.Title == "Trail switch");
        Assert.Empty(index.Find("Trail level 17"));
    }

    [Fact]
    public void Cyclic_item_links_stop_without_collapsing_legitimate_sibling_aliases()
    {
        var item = new Branch();
        item.Children.Add(item);
        var index = new SearchIndex(MenuModel.Build(new Trail { Branches = [item, item] }), new Host.LaniakeaContext());

        var hits = index.Find("Trail switch", int.MaxValue);
        Assert.Equal(2, hits.Count);
        Assert.All(hits, hit => Assert.Same(item, hit.Item!.Item));
        Assert.NotEqual(hits[0].Row!.ControlId, hits[1].Row!.ControlId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jump_with_keyboard_or_mouse_opens_and_scrolls_to_the_nested_leaf(bool keyboard)
    {
        var settings = new Atlas();
        var route = settings.Routes[0];
        var stop = route.Stops[0];
        var leaf = stop.Markers[0];
        leaf.Name = "Unique destination";
        // The target starts offscreen even after opening just its outer editor.
        for (var i = 0; i < 50; i++) stop.Markers.Insert(0, new Marker { Name = "Intermediate" });
        for (var i = 0; i < 10; i++) settings.Routes.Insert(0, new Route { Name = "Side route" });

        var previous = ImGui.GetCurrentContext();
        var host = ImGui.CreateContext();
        try
        {
            ImGui.SetCurrentContext(host);
            var io = ImGui.GetIO();
            io.DisplaySize = new Vector2(1920, 1080);
            io.DeltaTime = 1f / 60f;
            unsafe { io.NativePtr->IniFilename = null; }
            var options = new LaniakeaOptions { SingleInstance = false, MenuParts = MenuParts.Search, AutoSave = false };
            using var app = LaniakeaMenu.Create(settings, options);
            var frame = app.Attach(new FakeBackend());
            Fonts.UseBuiltIn();
            void Draw(int count = 1)
            {
                for (var i = 0; i < count; i++)
                {
                    ImGui.NewFrame();
                    frame.Draw();
                    ImGui.Render();
                    frame.CompleteFrame();
                    Assert.Null(app.Error);
                }
            }

            Draw(3);
            var menu = app.Runtime!.Menu;
            Assert.Equal("Home", menu.CurrentPage.Name);
            io.AddKeyEvent(ImGuiKey.ModCtrl, true);
            io.AddKeyEvent(ImGuiKey.K, true);
            Draw();
            io.AddKeyEvent(ImGuiKey.K, false);
            io.AddKeyEvent(ImGuiKey.ModCtrl, false);
            Draw(2);
            io.AddInputCharactersUTF8(leaf.Name);
            Draw(2);

            if (keyboard)
            {
                io.AddKeyEvent(ImGuiKey.Enter, true);
                Draw();
                io.AddKeyEvent(ImGuiKey.Enter, false);
            }
            else
            {
                var bounds = menu.ScreenBounds;
                var theme = menu.CurrentTheme;
                io.AddMousePosEvent(bounds.X + 36 * menu.Scale, bounds.Y + (theme.NavTop + 18) * menu.Scale);
                Draw();
                io.AddMouseButtonEvent(0, true);
                Draw();
                io.AddMouseButtonEvent(0, false);
            }
            Draw(2);

            Assert.Equal("Atlas", menu.CurrentPage.Name);
            var routes = app.Setup.Model.RowsOf(nameof(settings.Routes)).Single();
            var outer = Assert.Single(Entries(routes), entry => ReferenceEquals(entry.Item, route));
            var stops = Assert.Single(outer.Rows);
            var middle = Assert.Single(Entries(stops));
            var markers = Assert.Single(middle.Rows, row => row.Member!.Name == nameof(Stop.Markers));
            var deepest = Assert.Single(Entries(markers), entry => ReferenceEquals(entry.Item, leaf));
            Assert.True(outer.Open);
            Assert.All(Entries(routes).Where(other => other != outer), other => Assert.False(other.Open));
            Assert.True(middle.Open);
            Assert.True(deepest.Open);
            Assert.True(markers.Parent!.Expanded);
            Assert.True(Assert.Single(deepest.Rows).Visible);

            var window = menu.ScreenBounds;
            var t = menu.CurrentTheme;
            var scale = menu.Scale;
            var leafTop = deepest.Top + t.RowHeight;
            var viewTop = window.Y + t.TopBarHeight + t.WorkspacePaddingTop;
            var viewBottom = window.Y + window.H / scale - t.WorkspacePaddingBottom;
            Assert.InRange(leafTop, viewTop, viewBottom - t.RowHeight);
        }
        finally
        {
            ImGui.DestroyContext(host);
            ImGui.SetCurrentContext(previous);
        }
    }
}
