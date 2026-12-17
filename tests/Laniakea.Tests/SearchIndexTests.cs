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
        [Toggle(Description = "Diamonds")] public bool Boxes = true;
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
    public void Options_under_a_closed_cog_are_found_and_the_jump_opens_it()
    {
        var model = MenuModel.Build(new Conditional());
        var index = new SearchIndex(model);
        var parent = model.Pages[0].Sections[0].Rows.Single(row => row.Label == "Parent");

        var child = Assert.Single(index.Find("child option"));
        Assert.False(parent.Expanded);
        child.Expand();
        Assert.True(parent.Expanded);
        Assert.Single(index.Find("child option"));
    }
    public sealed class ListItem
    {
        [Text] public string Name = "Berlin";
        [Toggle] public bool Visible;
    }

    public sealed class Locations
    {
        [ListOf(typeof(ListItem))] public List<ListItem> Cities = [new()];
    }

    [Fact]
    public void Search_indexes_list_items_before_the_first_draw_and_tracks_renames_and_removals()
    {
        var settings = new Locations();
        var index = new SearchIndex(MenuModel.Build(settings), new Host.LaniakeaContext());
        var first = index.Find("Berlin").First();
        Assert.NotNull(first.Item);
        first.Expand();
        Assert.True(first.Item.Open);
        settings.Cities[0].Name = "Hamburg";
        Assert.Empty(index.Find("Berlin"));
        Assert.NotEmpty(index.Find("Hamburg"));
        settings.Cities.Clear();
        Assert.Empty(index.Find("Hamburg"));
    }

    [Fact]
    public void Jump_to_last_item_measures_expanded_rows_before_the_first_frame()
    {
        var settings = new Locations
        {
            Cities = Enumerable.Range(1, 200).Select(i => new ListItem { Name = $"City {i}" }).ToList(),
        };
        var index = new SearchIndex(MenuModel.Build(settings), new Host.LaniakeaContext());
        var hit = index.Find("City 200").First();
        hit.Expand();
        var list = Assert.IsAssignableFrom<Lists.IListItemSource>(hit.List!.Control);
        var theme = Themes.Dark;
        var offset = list.Reveal(hit.Row!, theme);
        Assert.Equal(201 * theme.RowHeight, offset);
        Assert.True(hit.List.Control.Height(theme) >= offset + 2 * theme.RowHeight);
    }

    [Fact]
    public void A_steady_query_reuses_results_but_conditions_are_live()
    {
        var settings = new Conditional();
        var index = new SearchIndex(MenuModel.Build(settings), new Host.LaniakeaContext());
        var initial = index.Find("aim");
        for (var i = 0; i < 10; i++) index.Find("aim");
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) index.Find("aim");
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.Same(initial, index.Find("aim"));
        settings.Esp = true;
        Assert.Contains(index.Find("aim"), r => r.Title == "Hidden aim");
    }

    [Fact]
    public void Search_selection_stays_on_the_same_setting_when_a_match_appears_above_it()
    {
        var settings = new Conditional();
        var index = new SearchIndex(MenuModel.Build(settings), new Host.LaniakeaContext());
        var before = index.Find("aim");
        var selected = Array.FindIndex(before.ToArray(), result => result.Title == "Always aim");

        settings.Esp = true;
        var after = index.Find("aim");
        var retained = Shell.SearchBox.RetainSelection(before, selected, after);
        Assert.True(retained > selected);
        Assert.Same(before[selected], after[retained]);
        Assert.Equal(selected, Shell.SearchBox.RetainSelection(after, retained, before));
    }

    [Fact]
    public void Search_selection_survives_reindexing_a_large_list_and_falls_back_after_removal()
    {
        var settings = new Locations
        {
            Cities = Enumerable.Range(1, 200).Select(i => new ListItem { Name = $"City {i}" }).ToList(),
        };
        var index = new SearchIndex(MenuModel.Build(settings), new Host.LaniakeaContext());
        var before = index.Find("city", int.MaxValue);
        Assert.True(before.Count > 200);
        var selected = before.Count - 1;

        settings.Cities.Insert(0, new ListItem { Name = "City new" });
        var after = index.Find("city", int.MaxValue);
        var retained = Shell.SearchBox.RetainSelection(before, selected, after);
        Assert.NotSame(before[selected], after[retained]);
        Assert.Same(before[selected].Item, after[retained].Item);
        Assert.Same(before[selected].Row, after[retained].Row);

        settings.Cities.RemoveAt(settings.Cities.Count - 1);
        var remaining = index.Find("city", int.MaxValue);
        Assert.Equal(remaining.Count - 1, Shell.SearchBox.RetainSelection(after, retained, remaining));
    }

    [Fact]
    public void Search_scroll_keeps_the_selection_visible_beyond_eight_results()
    {
        Assert.Equal(6, Shell.SearchBox.ScrollStart(0, 10, 5, 15));
        Assert.Equal(2, Shell.SearchBox.ScrollStart(6, 2, 5, 15));
        Assert.Equal(0, Shell.SearchBox.ScrollStart(6, 1, 5, 2));
    }

    [Fact]
    public void Extending_a_query_scores_only_prior_matches_and_preserves_full_search_order()
    {
        var settings = new Locations
        {
            Cities = Enumerable.Range(1, 200).Select(i => new ListItem { Name = $"City {i}" }).ToList(),
        };
        var model = MenuModel.Build(settings);
        var app = new Host.LaniakeaContext();
        var index = new SearchIndex(model, app);
        var initial = index.Find("city 1", int.MaxValue);
        Assert.True(initial.Count > 8);
        Assert.Equal(8, index.Find("city 1").Count);
        var fullScanCount = index.LastScoredEntryCount;
        var narrowed = index.Find("CITY 12", int.MaxValue);
        Assert.Equal(initial.Count, index.LastScoredEntryCount);
        Assert.True(index.LastScoredEntryCount < fullScanCount);
        var fresh = new SearchIndex(model, app).Find("CITY 12", int.MaxValue);
        Assert.Equal(fresh.Select(r => r.Row), narrowed.Select(r => r.Row));

        // A rename after a miss must invalidate the empty candidate set.
        Assert.Empty(index.Find("new", int.MaxValue));
        settings.Cities[^1].Name = "New city";
        Assert.NotEmpty(index.Find("new c", int.MaxValue));
        Assert.NotEmpty(index.Find("city", int.MaxValue)); // backspacing / replacing can add candidates
    }

    [Fact]
    public void Descriptions_can_add_matches_at_three_characters()
    {
        var index = Index();
        Assert.Empty(index.Find("di"));
        Assert.Equal("Boxes", Assert.Single(index.Find("dia")).Title);
    }

    [Fact]
    public void Translation_refreshes_titles_sections_descriptions_and_heading_cache()
    {
        var app = new Host.LaniakeaContext();
        var index = new SearchIndex(MenuModel.Build(new Sample()), app);
        Assert.Empty(index.Find("Sichtfeld"));
        app.Translate = key => key switch
        {
            "Field of view" => "Sichtfeld", "Targeting" => "Zielauswahl",
            "Aimbot" => "Zielhilfe", "@culture" => "de-DE", _ => null,
        };
        Assert.Single(index.Find("Sichtfeld"));
        Assert.NotEmpty(index.Find("Zielauswahl"));
        Assert.Equal("ZIELHILFE", app.Heading("Aimbot", "AIMBOT"));
        Assert.Equal("15.12.2026", DateControl.FormatDate(new DateOnly(2026, 12, 15), app.DisplayCulture));
        app.Translate = null;
        Assert.Empty(index.Find("Sichtfeld"));
        Assert.Equal("AIMBOT", app.Heading("Aimbot", "AIMBOT"));
    }
}
