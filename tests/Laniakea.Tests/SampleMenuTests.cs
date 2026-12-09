using Laniakea.Input;
using Laniakea.Layout;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Tests;

// The real sample menu (samples/Laniakea.Sample/Settings.cs, linked into this project).
public class SampleMenuTests
{
    private static readonly MenuModel Model = MenuModel.Build(new global::Settings());
    private static readonly Theme Theme = SampleTheme.Value;

    [Fact]
    public void Sample_builds_with_its_pages_in_groups()
    {
        Assert.Equal(["Combat", "Visuals", "Misc", "Settings"], Model.Groups.Select(g => g.Name));
        Assert.Equal(11, Model.Pages.Count);
        Assert.Equal("Aimbot", Model.Pages[0].Name);
    }

    [Fact]
    public void Profile_is_found_for_the_sidebar()
    {
        var profile = Assert.IsType<SearchResult>(Model.Profile);
        Assert.Equal("Profile", profile.Page.Name);
        Assert.IsType<ProfileControl>(profile.Row!.Control);
    }

    [Fact]
    public void Every_page_fits_the_window_without_scrolling()
    {
        var cards = new SectionCard(new Skin(Theme), new Interaction(Key.Insert, Key.Delete));
        var workspace = Theme.WindowHeight - Theme.TopBarHeight - Theme.WorkspacePaddingTop - Theme.WorkspacePaddingBottom;
        var limits = new[] { workspace - Footer.Height - Theme.SectionGap, workspace };

        foreach (var page in Model.Pages)
            for (var column = 0; column < 2; column++)
            {
                var sections = page.On(null).Where(s => s.Column == column).ToList();
                var height = sections.Sum(cards.Height) + Math.Max(0, sections.Count - 1) * Theme.SectionGap;
                Assert.True(height <= limits[column], $"{page.Name}, column {column}: {height} > {limits[column]}");
            }
    }

    [Fact]
    public void Sidebar_lists_every_page_without_scrolling()
    {
        var t = Theme;
        var model = Laniakea.Builtin.MenuSetup.Build(new global::Settings(), new LaniakeaOptions()).Model; // Laniakea UI's own pages too
        var list = model.Groups.Sum(g => (g.Name is null ? 0 : t.GroupLabelHeight + t.GroupLabelGap)
            + g.Pages.Count * (t.NavItemHeight + t.NavItemGap) + t.GroupGap) - t.GroupGap - t.NavItemGap;
        var bottom = t.WindowHeight - t.SidebarPaddingY - t.ProfileCardHeight - t.SectionGap - t.ItemInset - t.ButtonHeight;
        var room = bottom - t.ItemInset - t.NavTop;
        Assert.True(list <= room, $"page list {list} > {room}");
    }
}
