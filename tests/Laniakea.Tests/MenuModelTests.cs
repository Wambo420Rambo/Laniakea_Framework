using System.Numerics;
using Laniakea.Model;

namespace Laniakea.Tests;

public class MenuModelTests
{
    // The sample settings class from the original design goal (minus the hitbox picker).
    private sealed class Sample
    {
        [Page("Aimbot", Group = "Combat", Icon = Icon.Aim)]
        [Section("Targeting", Icon = Icon.Crosshair)]
        [Toggle] public bool Enabled = true;
        [Keybind] public Bind AimKey = new(Key.Mouse5);
        [Slider(0, 180, Format = "0°", Label = "Field of view")]
        public float Fov = 42;
        [Dropdown("Closest enemy", "Lowest health", "Crosshair")]
        public int TargetMode;

        [Section("Aim point", Column = 1)]
        [Dropdown] public Bone AimBone;

        [Page("ESP", Group = "Visuals", Icon = Icon.Eye)]
        [Section("Boxes")]
        [Color] public Vector4 BoxColor = new(1, 0, 0, 1);
    }

    public enum Bone { Head, UpperChest, Pelvis }

    [Fact]
    public void Pages_sections_and_rows_follow_the_file()
    {
        var model = MenuModel.Build(new Sample());

        Assert.Equal(["Aimbot", "ESP"], model.Pages.Select(p => p.Name));
        Assert.Equal(["Combat", "Visuals"], model.Groups.Select(g => g.Name));

        var aimbot = model.Pages[0];
        Assert.Equal(["Targeting", "Aim point"], aimbot.Sections.Select(s => s.Title));
        Assert.Equal([0, 1], aimbot.Sections.Select(s => s.Column));
        Assert.Equal(["Enabled", "Aim key", "Field of view", "Target mode"],
            aimbot.Sections[0].Rows.Select(r => r.Label));
    }

    [Fact]
    public void Enum_dropdown_lists_the_enum_values_as_labels()
    {
        var attribute = new DropdownAttribute();
        Assert.Equal(["Head", "Upper chest", "Pelvis"], attribute.OptionsFor(typeof(Bone)));
    }

    [Fact]
    public void Rows_write_back_to_the_settings_object()
    {
        var settings = new Sample();
        var row = MenuModel.Build(settings).Pages[0].Sections[0].Rows[0];

        row.Member!.Set(false);

        Assert.False(settings.Enabled);
        Assert.Equal(false, row.Member!.Get());
    }

    private sealed class Indexed
    {
        [Page("Main")]
        [Slider(0, 100)] public float Fov = 90;
        [Button] public void Press() { }
        [Section("Aim")] public Nested Aim = new();
    }

    private sealed class Nested
    {
        [Slider(0, 10)] public float Smooth = 2;
    }

    [Fact]
    public void RowsOf_finds_nested_members_and_leaves_methods_out()
    {
        var model = MenuModel.Build(new Indexed());
        Assert.Single(model.RowsOf("Fov"));
        Assert.Single(model.RowsOf("Aim.Smooth"));
        Assert.Empty(model.RowsOf("Press"));
        Assert.Empty(model.RowsOf("Missing"));
    }

    private sealed class NoPages
    {
        [Toggle] public bool A;
        [Section("Later")]
        [Toggle] public bool B;
    }

    [Fact]
    public void Members_before_any_page_go_on_a_Settings_page_in_an_untitled_card()
    {
        var page = Assert.Single(MenuModel.Build(new NoPages()).Pages);
        Assert.Equal("Settings", page.Name);
        Assert.Equal(["", "Later"], page.Sections.Select(s => s.Title));
    }

    private class BaseSettings
    {
        [Page("Base")]
        [Toggle] public bool FromBase;
    }

    private sealed class DerivedSettings : BaseSettings
    {
        [Page("Derived")]
        [Toggle] public bool FromDerived;
    }

    [Fact]
    public void Base_class_members_come_first()
    {
        var model = MenuModel.Build(new DerivedSettings());
        Assert.Equal(["Base", "Derived"], model.Pages.Select(p => p.Name));
    }

    // ── Mistakes fail at start-up and name the member ─────────────────

    private sealed class ToggleOnFloat { [Toggle] public float Fov; }
    private sealed class ReadonlyField { [Toggle] public readonly bool On; }
    private sealed class GetOnly { [Toggle] public bool On => true; }
    private sealed class PrivateField { [Toggle] private bool _on; public bool On => _on; }
    private sealed class StaticField { [Toggle] public static bool On; }
    private sealed class BadColumn { [Section("A", Column = 2)][Toggle] public bool On; }
    private sealed class SamePageTwice { [Page("A")][Toggle] public bool X; [Page("A")][Toggle] public bool Y; }
    private sealed class SamePageDifferentCase { [Page("A")][Toggle] public bool X; [Page("a")][Toggle] public bool Y; }
    private sealed class SliderOnString { [Slider(0, 1)] public string Name = ""; }
    private sealed class SliderBackwards { [Slider(5, 1)] public float Value; }
    private sealed class DropdownNoOptionsOnInt { [Dropdown] public int Mode; }
    private sealed class DropdownOptionsOnEnum { [Dropdown("A", "B")] public Bone Mode; }
    private sealed class KeybindOnInt { [Keybind] public int Key; }
    private sealed class KeybindOnKey { [Keybind] public Key Aim; }
    private sealed class ColorOnInt { [Color] public int Colour; }

    [Theory]
    [InlineData(typeof(ToggleOnFloat), "[Toggle] on ToggleOnFloat.Fov: needs a bool member, but it is a float.")]
    [InlineData(typeof(ReadonlyField), "[Toggle] on ReadonlyField.On: the member is readonly.")]
    [InlineData(typeof(GetOnly), "[Toggle] on GetOnly.On: the member has no setter.")]
    [InlineData(typeof(PrivateField), "PrivateField._on has a Laniakea UI attribute but is not public.")]
    [InlineData(typeof(StaticField), "StaticField.On has a Laniakea UI attribute but is static.")]
    [InlineData(typeof(BadColumn), "[Section] on BadColumn.On: Column must be 0 (left) or 1 (right), not 2.")]
    [InlineData(typeof(SamePageTwice), "[Page] on SamePageTwice.Y: there is already a page called \"A\".")]
    [InlineData(typeof(SamePageDifferentCase), "[Page] on SamePageDifferentCase.Y: there is already a page called \"a\".")]
    [InlineData(typeof(SliderOnString), "[Slider] on SliderOnString.Name: needs a float or int or Vector2 member, but it is a string.")]
    [InlineData(typeof(SliderBackwards), "[Slider] on SliderBackwards.Value: Max (1) must be greater than Min (5).")]
    [InlineData(typeof(DropdownNoOptionsOnInt), "[Dropdown] on DropdownNoOptionsOnInt.Mode: needs an enum member")]
    [InlineData(typeof(DropdownOptionsOnEnum), "[Dropdown] on DropdownOptionsOnEnum.Mode: needs an int member, but it is a Bone.")]
    [InlineData(typeof(KeybindOnInt), "[Keybind] on KeybindOnInt.Key: needs a Bind member, but it is an int.")]
    [InlineData(typeof(KeybindOnKey), "[Keybind] on KeybindOnKey.Aim: needs a Bind, not a plain Key")]
    [InlineData(typeof(ColorOnInt), "[Color] on ColorOnInt.Colour: needs a Vector4 member, but it is an int.")]
    public void Mistakes_are_reported_with_the_member(Type settingsType, string message)
    {
        var settings = Activator.CreateInstance(settingsType, nonPublic: true)!;
        var error = Assert.Throws<InvalidOperationException>(() => MenuModel.Build(settings));
        Assert.StartsWith(message, error.Message);
    }
}
