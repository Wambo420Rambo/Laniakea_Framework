using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Tests;

public class FlagsDropdownTests
{
    [Flags]
    public enum Shown { None = 0, Name = 1, HasBomb = 2, Weapon = 4, NameAndWeapon = Name | Weapon }

    [Flags]
    public enum Empty { None = 0 }

    private sealed class Sample
    {
        [Dropdown] public Shown Flags = Shown.Name;
    }

    [Fact]
    public void Lists_single_flags_only_as_labels()
    {
        Assert.Equal(["Name", "Has bomb", "Weapon"], new DropdownAttribute().OptionsFor(typeof(Shown)));
    }

    [Fact]
    public void Flags_enum_gets_the_multi_select()
    {
        var row = MenuModel.Build(new Sample()).Pages[0].Sections[0].Rows[0];
        Assert.IsType<FlagsDropdownControl<Shown>>(row.Control);
    }

    [Fact]
    public void Flags_enum_without_flags_is_rejected()
    {
        Assert.Throws<NotSupportedException>(() => new DropdownAttribute().CreateControl(typeof(Empty)));
    }
}

public class TextControlTests
{
    private sealed class Wrong
    {
        [Text] public int Count;
    }

    private sealed class Right
    {
        [Text(Placeholder = "LANIAKEA")] public string Watermark = "";
    }

    [Fact]
    public void Text_needs_a_string()
    {
        var error = Assert.Throws<InvalidOperationException>(() => MenuModel.Build(new Wrong()));
        Assert.Contains("[Text] on Wrong.Count", error.Message);
    }

    [Fact]
    public void Text_on_a_string_builds() =>
        Assert.IsType<TextControl>(MenuModel.Build(new Right()).Pages[0].Sections[0].Rows[0].Control);
}

public sealed class ProfileTests : IDisposable
{
    private sealed class Sample
    {
        [Page("Profile")]
        [Section("Profile")]
        [Profile] public UserProfile Profile = new();
    }

    private sealed class NoProfile
    {
        [Toggle] public bool On;
    }

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"laniakea-profile-{Guid.NewGuid():N}.json");

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
    }

    [Fact]
    public void Profile_needs_a_UserProfile()
    {
        Assert.Throws<InvalidOperationException>(() => MenuModel.Build(new BadProfile()));
    }

    private sealed class BadProfile
    {
        [Profile] public string Name = "";
    }

    [Fact]
    public void No_profile_means_no_sidebar_card() => Assert.Null(MenuModel.Build(new NoProfile()).Profile);

    [Fact]
    public void Profile_is_saved_and_loaded()
    {
        var before = new Sample { Profile = { Name = "player", Tagline = "in game", Picture = @"C:\pics\me.png" } };
        new SettingsFile(MenuModel.Build(before), _path, null).Save();

        var after = new Sample();
        new SettingsFile(MenuModel.Build(after), _path, null).Load();

        Assert.Equal("player", after.Profile.Name);
        Assert.Equal("in game", after.Profile.Tagline);
        Assert.Equal(@"C:\pics\me.png", after.Profile.Picture);
    }
}

public class TextKeysTests
{
    [Theory]
    [InlineData(Key.Delete, true)]
    [InlineData(Key.Backspace, true)]
    [InlineData(Key.A, true)]
    [InlineData(Key.D5, true)]
    [InlineData(Key.Period, true)]
    [InlineData(Key.End, true)]
    [InlineData(Key.F12, false)]
    [InlineData(Key.Insert, false)]
    [InlineData(Key.Pause, false)]
    [InlineData(Key.Mouse4, false)]
    public void Typing_keys_are_recognised(Key key, bool typing) => Assert.Equal(typing, Laniakea.Input.TextKeys.Contains(key));
}

public sealed class ProfilePictureTests : IDisposable
{
    private readonly string _source = Path.Combine(Path.GetTempPath(), $"pic-{Guid.NewGuid():N}.png");

    public ProfilePictureTests() => File.WriteAllBytes(_source, [1, 2, 3]);

    public void Dispose()
    {
        File.Delete(_source);
        PictureFiles.Delete(PictureFiles.Avatar + ".png");
    }

    [Fact]
    public void Picked_picture_is_copied_next_to_the_exe_and_saved_by_name()
    {
        var saved = PictureFiles.Store(_source);

        Assert.Equal(PictureFiles.Avatar + ".png", saved);
        var copy = PictureFiles.Resolve(saved)!;
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, PictureFiles.Avatar + ".png"), copy);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(copy));

        PictureFiles.Delete(saved);
        Assert.False(File.Exists(copy));
    }

    [Fact]
    public void Full_paths_from_older_settings_still_resolve() =>
        Assert.Equal(_source, PictureFiles.Resolve(_source));

    [Fact]
    public void Delete_never_touches_files_that_are_not_the_copy()
    {
        PictureFiles.Delete(_source);
        Assert.True(File.Exists(_source));
    }
}

public class RangeSliderTests
{
    private sealed class Sample
    {
        [Slider(0, 500, Step = 10, Suffix = " m")] public System.Numerics.Vector2 Range = new(0, 150);
    }

    [Fact]
    public void Slider_on_a_Vector2_is_a_range_slider()
    {
        var row = MenuModel.Build(new Sample()).Pages[0].Sections[0].Rows[0];
        var control = Assert.IsType<RangeSliderControl>(row.Control);
        Assert.Equal("0 – 150 m", control.Text(new(0, 150)));
    }

    [Fact]
    public void Sanitize_clamps_and_puts_the_low_value_first()
    {
        var sample = new Sample { Range = new(900, -20) };
        var row = MenuModel.Build(sample).Pages[0].Sections[0].Rows[0];
        row.Control.Sanitize(row.Member!);
        Assert.Equal(new System.Numerics.Vector2(0, 500), sample.Range);
    }
}

public class TextListTests
{
    private sealed class Wrong
    {
        [TextList] public string Names = "";
    }

    private sealed class Right
    {
        [TextList(Placeholder = "name")] public List<string> Names = [];
    }

    [Fact]
    public void TextList_needs_a_list_of_strings()
    {
        var error = Assert.Throws<InvalidOperationException>(() => MenuModel.Build(new Wrong()));
        Assert.Contains("[TextList] on Wrong.Names", error.Message);
    }

    [Fact]
    public void TextList_on_a_list_builds() =>
        Assert.IsType<TextListControl>(MenuModel.Build(new Right()).Pages[0].Sections[0].Rows[0].Control);

    [Fact]
    public void An_empty_list_reads_Empty() => Assert.Equal("Empty", TextListControl.Summary([], 100));
}
