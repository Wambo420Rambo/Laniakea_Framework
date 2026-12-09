using Laniakea.Model;

namespace Laniakea.Tests;

public class SearchIndexTests
{
    private sealed class Sample
    {
        [Page("Aimbot", Group = "Combat")]
        [Section("Targeting")]
        [Toggle] public bool Enabled = true;
        [Slider(0, 180, Label = "Field of view")] public float Fov = 42;

        [Section("Filters")]
        [Toggle] public bool VisibleOnly;

        [Page("ESP", Group = "Visuals")]
        [Section("Boxes")]
        [Toggle] public bool Boxes = true;
    }

    private sealed class Conditional
    {
        [Page("Aimbot")]
        [Section("Targeting")]
        [Toggle(Label = "Esp")] public bool Esp;
        [Toggle(Label = "Hidden aim", ShowIf = nameof(Esp))] public bool HiddenAim;
        [Toggle(Label = "Always aim")] public bool AlwaysAim;
        [Toggle(Label = "Parent")] public bool Parent;
        [Toggle(Label = "Child option", OptionsOf = nameof(Parent))] public bool ChildOption;

        [Section("Secret", ShowIf = nameof(Esp))]
        [Toggle(Label = "Secret option")] public bool SecretOption;
    }

    private static SearchIndex Index() => new(MenuModel.Build(new Sample()));

    [Fact]
    public void Empty_query_finds_nothing() => Assert.Empty(Index().Find("  "));

    [Fact]
    public void Finds_settings_by_label_and_says_where_they_are()
    {
        var result = Assert.Single(Index().Find("field"));
        Assert.Equal("Field of view", result.Title);
        Assert.Equal("Aimbot · Targeting", result.Where);
    }

    [Fact]
    public void Pages_come_before_settings_with_the_same_match()
    {
        var results = Index().Find("esp");
        Assert.Null(results[0].Row);
        Assert.Equal("ESP", results[0].Title);
        Assert.Equal("Visuals", results[0].Where);
    }

    [Fact]
    public void Section_title_finds_every_row_of_the_card()
    {
        var result = Assert.Single(Index().Find("filters"));
        Assert.Equal("Visible only", result.Title);
    }

    [Fact]
    public void Word_starts_rank_above_matches_inside_a_word()
    {
        // "view" starts a word in "Field of view"; "ox" is inside "Boxes".
        Assert.Equal("Field of view", Index().Find("view")[0].Title);
        Assert.Equal(["Boxes"], Index().Find("oxe").Where(r => r.Row is not null).Select(r => r.Title));
    }

    [Fact]
    public void Matching_is_case_insensitive() => Assert.NotEmpty(Index().Find("AIMBOT"));

    // Hidden rows and cards are not results; a visible row on the same page still is.
    [Fact]
    public void A_hidden_ShowIf_row_is_not_found_but_a_visible_match_on_its_page_is()
    {
        var index = new SearchIndex(MenuModel.Build(new Conditional()));

        Assert.DoesNotContain(index.Find("hidden aim"), result => result.Row is not null);
        var visible = Assert.Single(index.Find("always aim"), result => result.Row is not null);
        Assert.Equal("Aimbot", visible.Page.Name);
    }

    [Fact]
    public void A_hidden_section_hides_its_rows_from_search()
    {
        var index = new SearchIndex(MenuModel.Build(new Conditional()));

        Assert.Empty(index.Find("secret option"));
        Assert.DoesNotContain(index.Find("secret"), result => result.Section?.Title == "Secret");
    }

    [Fact]
    public void Turning_the_ShowIf_member_on_makes_hidden_rows_and_cards_findable()
    {
        var settings = new Conditional();
        var index = new SearchIndex(MenuModel.Build(settings));

        Assert.Empty(index.Find("hidden aim"));
        settings.Esp = true;

        Assert.Single(index.Find("hidden aim"));
        Assert.Single(index.Find("secret option"));
    }

    [Fact]
    public void Options_under_a_closed_cog_are_not_found_until_it_opens()
    {
        var model = MenuModel.Build(new Conditional());
        var index = new SearchIndex(model);
        var parent = model.Pages[0].Sections[0].Rows.Single(row => row.Label == "Parent");

        Assert.Empty(index.Find("child option"));
        parent.Expanded = true;
        Assert.Single(index.Find("child option"));
    }
}
