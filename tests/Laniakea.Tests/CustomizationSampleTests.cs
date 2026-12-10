using System.Numerics;
using Laniakea.Customization;
using Laniakea.Customization.Astra;
using Laniakea.Customization.Wayfinder;

namespace Laniakea.Tests;

/// <summary>What samples/Laniakea.Customization.Sample promises, without a window.</summary>
public sealed class CustomizationSampleTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "laniakea-customization-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    // ── Program ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData("custom", Mode.Custom)]
    [InlineData("complex", Mode.Complex)]
    [InlineData("Complex", Mode.Complex)]
    public void Both_modes_are_read(string argument, Mode mode) => Assert.Equal(mode, SampleMode.Parse([argument]));

    [Fact]
    public void Anything_else_gets_the_usage_text()
    {
        Assert.Null(SampleMode.Parse([]));
        Assert.Null(SampleMode.Parse(["basic"]));
        Assert.Null(SampleMode.Parse(["custom", "complex"]));
        Assert.Contains("custom", SampleMode.Usage);
        Assert.Contains("complex", SampleMode.Usage);
    }

    [Fact]
    public void Each_menu_has_its_own_folder() =>
        Assert.NotEqual(SampleMode.DataDirectory(Mode.Custom), SampleMode.DataDirectory(Mode.Complex));

    // ── Astra ───────────────────────────────────────────────────────────

    [Fact]
    public void Astra_has_three_pages()
    {
        using var menu = AstraMenu.Create(_folder);
        Assert.Equal(["Overview", "Loadout", "Appearance"], menu.Pages.Names);
    }

    [Theory]
    [InlineData(LoadoutPreset.Balanced, "Pulse Rifle", "Sidearm", "Beacon")]
    [InlineData(LoadoutPreset.Precision, "Precision Rifle", "Sidearm", "Shield")]
    [InlineData(LoadoutPreset.Support, "Support Tool", "Scanner", "Med Kit")]
    public void A_preset_fills_the_three_slots(LoadoutPreset preset, string primary, string secondary, string utility)
    {
        var settings = new AstraSettings { Loadout = { Primary = "Support Tool", Secondary = "Repair Kit", Utility = "Shield" } };
        settings.Loadout.Preset = preset;
        Assert.Equal((primary, secondary, utility), (settings.Loadout.Primary, settings.Loadout.Secondary, settings.Loadout.Utility));
        Assert.Equal(preset.ToString(), settings.ActivePreset);
    }

    [Fact]
    public void A_slot_changed_by_hand_makes_the_preset_Custom()
    {
        var settings = new AstraSettings();
        Assert.Equal("Balanced", settings.ActivePreset);
        settings.Loadout.Utility = "Med Kit";
        Assert.Equal("Custom", settings.ActivePreset);
    }

    [Fact]
    public void Reset_appearance_leaves_the_loadout_alone()
    {
        var settings = new AstraSettings();
        settings.Loadout.Preset = LoadoutPreset.Support;
        settings.Appearance.Accent = Vector4.One;
        settings.Appearance.Artwork = SidebarArtwork.Minimal;
        settings.Appearance.SidebarOpacity = 50;
        settings.Appearance.CompactNavigation = true;
        settings.Appearance.MotionEffects = false;

        settings.ResetAppearance();

        var defaults = new Appearance();
        Assert.Equal(AstraTheme.For(defaults), AstraTheme.For(settings.Appearance));
        Assert.Equal(SidebarArtwork.Orbit, settings.Appearance.Artwork);
        Assert.Equal(LoadoutPreset.Support, settings.Loadout.Preset);
    }

    [Fact]
    public void The_appearance_page_changes_the_theme()
    {
        var normal = AstraTheme.For(new Appearance());
        var changed = AstraTheme.For(new Appearance { SidebarOpacity = 50, CompactNavigation = true, MotionEffects = false, Accent = Vector4.One });
        Assert.Equal(0.85f, normal.SidebarTop.W, 3);
        Assert.Equal(0.5f, changed.SidebarTop.W, 3);
        Assert.True(changed.NavItemHeight < normal.NavItemHeight);
        Assert.True(changed.AnimationSpeed > normal.AnimationSpeed);
        Assert.NotEqual(normal.Accent, changed.Accent);
    }

    // ── Wayfinder ───────────────────────────────────────────────────────

    [Fact]
    public void Wayfinder_has_seven_pages_in_order()
    {
        using var menu = WayfinderMenu.Create(_folder);
        Assert.Equal(["Overview", "Gameplay", "World & HUD", "Controls", "Activity Log", "Profiles", "About"], menu.Pages.Names);
    }

    [Fact]
    public void Wayfinder_starts_as_Explorer_and_a_change_by_hand_makes_it_Custom()
    {
        var settings = new WayfinderSettings();
        Assert.Equal("Explorer", Profile.ActiveName(settings));
        settings.World.HudScale = 101;
        Assert.Equal("Custom", Profile.ActiveName(settings));
    }

    [Fact]
    public void Profiles_change_only_what_they_list()
    {
        foreach (var profile in Profile.All)
        {
            var settings = new WayfinderSettings();
            settings.Gameplay.CameraDistance = 8;
            settings.Gameplay.CommonMaterials = false;
            settings.World.MapMarkerRange = 900;
            settings.World.ShowStaminaBar = false;
            settings.Controls.MouseSensitivity = 9;
            profile.Apply(settings);
            Assert.Equal(profile.Name, Profile.ActiveName(settings));
            Assert.Equal((8, false, 900, false, 9), (settings.Gameplay.CameraDistance, settings.Gameplay.CommonMaterials,
                settings.World.MapMarkerRange, settings.World.ShowStaminaBar, settings.Controls.MouseSensitivity));
        }

        var minimal = new WayfinderSettings { Gameplay = { EnableAutoPickup = true } };
        Profile.MinimalHud.Apply(minimal);
        Assert.True(minimal.Gameplay.EnableAutoPickup);
        Assert.False(minimal.HighContrast);

        var accessible = new WayfinderSettings { World = { ShowCompass = false } };
        Profile.Accessibility.Apply(accessible);
        Assert.False(accessible.World.ShowCompass);
        Assert.True(accessible is { HighContrast: true, ReduceMotion: true });
    }

    [Fact]
    public void The_pickup_shortcut_is_the_gameplay_pages_two_switches()
    {
        var gameplay = new GameplaySettings();
        Assert.False(gameplay.PicksUpCommonMaterials);
        gameplay.PicksUpCommonMaterials = true;
        Assert.True(gameplay is { EnableAutoPickup: true, CommonMaterials: true });
        gameplay.PicksUpCommonMaterials = false;
        Assert.True(gameplay is { EnableAutoPickup: true, CommonMaterials: false });
    }

    [Fact]
    public void Settings_reach_the_theme_and_the_panels()
    {
        using var menu = WayfinderMenu.Create(_folder);
        Assert.True(menu.Panels["Compass"]!.Visible);
        menu.Set(s => s.World.ShowCompass, false);
        Assert.False(menu.Panels["Compass"]!.Visible);
        Assert.True(menu.Panels["Stamina"]!.Visible);

        var before = menu.Theme;
        menu.Set(Profile.Accessibility.Apply);
        Assert.NotEqual(before.Ink2, menu.Theme.Ink2);
        Assert.True(menu.Theme.AnimationSpeed > before.AnimationSpeed);
    }

    [Fact]
    public void The_log_starts_with_its_five_rows_and_the_counts_follow_them()
    {
        var log = new ActivityLog();
        Assert.Equal(
            [("Iron Ore", "Common material", 3, "00:41:52"), ("Moonleaf", "Rare material", 1, "00:40:18"),
             ("Oak Resin", "Common material", 2, "00:38:44"), ("Ancient Seal", "Quest item", 1, "00:35:10"),
             ("Iron Ore", "Common material", 2, "00:31:06")],
            log.Rows.Select(row => (row.Item, row.CategoryText, row.Quantity, row.Time)));
        Assert.Equal((3, 1, 1), Counts(log));

        log.AddSample();
        Assert.Equal(new Pickup("Iron Ore", PickupCategory.CommonMaterial, 1, "00:42:30"), log.Rows[^1]);
        Assert.Equal((4, 1, 1), Counts(log));

        log.Clear();
        Assert.Empty(log.Rows);
        Assert.Equal((0, 0, 0), Counts(log));
    }

    private static (int, int, int) Counts(ActivityLog log) =>
        (log.CountOf(PickupCategory.CommonMaterial), log.CountOf(PickupCategory.RareMaterial), log.CountOf(PickupCategory.QuestItem));
}
