using System.Numerics;
using Laniakea.Model;

namespace Laniakea.Tests;

public class SliderRangeTests
{
    [Theory]
    [InlineData(0.654f, 0.65f)]
    [InlineData(-3f, 0f)]
    [InlineData(7f, 1f)]
    public void Values_snap_to_the_step_and_stay_in_range(float raw, float snapped) =>
        Assert.Equal(snapped, new SliderRange(0, 1, 0.01f, null, "").Snap(raw), 4);

    [Fact]
    public void No_step_means_free_values() =>
        Assert.Equal(0.123f, new SliderRange(0, 1, 0, null, "").Snap(0.123f), 5);

    [Theory]
    [InlineData(0f, null, "", 42f, "42.00")]
    [InlineData(0f, "0°", "", 42f, "42°")]
    [InlineData(0.01f, null, "", 0.65f, "0.65")]
    [InlineData(0.5f, null, "", 2.5f, "2.5")]
    [InlineData(1f, null, " ms", 12f, "12 ms")]
    public void Value_text(float step, string? format, string suffix, float value, string text) =>
        Assert.Equal(text, new SliderRange(0, 100, step, format, suffix).Text(value));
}

public class ZonePickerTests
{
    private sealed class Offered
    {
        [ZonePicker(Zones = [Zone.Legs, Zone.Head, Zone.Head, Zone.Chest])] public Zone Target = Zone.Neck;
    }

    [Fact]
    public void Offers_the_named_zones_once_head_to_legs()
    {
        var picker = Assert.IsType<ZonePickerControl>(MenuModel.Build(new Offered()).AllRows.Single().Control);
        Assert.Equal([Zone.Head, Zone.Chest, Zone.Legs], picker.Zones);
    }

    [Fact]
    public void Offers_all_zones_by_default() =>
        Assert.Equal(Enum.GetValues<Zone>(), ((ZonePickerControl)new ZonePickerAttribute().CreateControl(typeof(Zone))).Zones);

    [Fact]
    public void A_zone_that_is_not_offered_becomes_the_first_one()
    {
        var settings = new Offered();
        var row = MenuModel.Build(settings).AllRows.Single();
        row.Control.Sanitize(row.Member!);
        Assert.Equal(Zone.Head, settings.Target);
    }

    [Fact]
    public void Needs_a_zone_member()
    {
        var error = Assert.Throws<InvalidOperationException>(() => MenuModel.Build(new WrongType()));
        Assert.Contains("[ZonePicker] on WrongType.Target", error.Message);
    }

    private sealed class WrongType
    {
        [ZonePicker] public int Target;
    }
}

public class BodyModelTests
{
    [Theory]
    [InlineData(70, 38, Zone.Head)]
    [InlineData(63, 60, Zone.Neck)]
    [InlineData(70, 90, Zone.Chest)]
    [InlineData(70, 130, Zone.Stomach)]
    [InlineData(70, 175, Zone.Pelvis)]
    [InlineData(30, 130, Zone.Arms)]
    [InlineData(52, 258, Zone.Legs)]
    public void Every_part_is_hit_when_all_are_offered(float x, float y, Zone zone) =>
        Assert.Equal(zone, BodyModel.HitTest(new Vector2(x, y), All));

    private static readonly Zone[] All = Enum.GetValues<Zone>();
    private static readonly Zone[] Simple = [Zone.Head, Zone.Chest, Zone.Arms, Zone.Legs];

    [Fact]
    public void One_torso_zone_gets_the_whole_torso_and_missing_parts_hit_nothing()
    {
        Assert.Equal(Zone.Chest, BodyModel.HitTest(new Vector2(70, 175), Simple));
        Assert.Null(BodyModel.HitTest(new Vector2(63, 60), Simple)); // no neck offered
    }

    [Fact]
    public void Empty_space_hits_nothing()
    {
        Assert.Null(BodyModel.HitTest(new Vector2(5, 5), All));
        Assert.Null(BodyModel.HitTest(new Vector2(-1, 100), All));
    }
}

public class ControlCreationTests
{
    public enum Mode { Closest, LowestHealth }

    private sealed class Settings
    {
        [Slider(0, 180)] public float Fov;
        [Slider(0, 50)] public int Prediction;
        [Keybind] public Bind AimKey = new();
        [Dropdown("A", "B")] public int Index;
        [Dropdown] public Mode Mode;
        [Section("Aim point", Column = 1)]
        [ZonePicker] public Zone Aim;
    }

    [Fact]
    public void Each_attribute_makes_its_control()
    {
        var rows = MenuModel.Build(new Settings()).Pages.Single().Sections.SelectMany(s => s.Rows).ToList();

        Assert.IsType<FloatSliderControl>(rows[0].Control);
        Assert.IsType<IntSliderControl>(rows[1].Control);
        Assert.IsType<BindControl>(rows[2].Control);
        Assert.IsType<DropdownControl>(rows[3].Control);
        Assert.IsType<EnumDropdownControl<Mode>>(rows[4].Control);
        var picker = Assert.IsType<ZonePickerControl>(rows[5].Control);
        Assert.True(picker.Wide);
    }

    [Fact]
    public void Zone_picker_card_fills_the_workspace_exactly()
    {
        // 14 top padding + picker + row gap + bottom padding = 560 − 56 − 14 − 18.
        var theme = Themes.Dark;
        var card = theme.CardPaddingX + new ZonePickerControl(Enum.GetValues<Zone>()).Height(theme) + theme.RowGap + theme.CardPaddingBottom;
        Assert.Equal(theme.WindowHeight - theme.TopBarHeight - theme.WorkspacePaddingTop - theme.WorkspacePaddingBottom, card);
    }
}
