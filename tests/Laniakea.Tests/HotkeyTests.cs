using Laniakea.Builtin;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Tests;

public class HotkeyTests
{
    private sealed class Sample
    {
        [Toggle(Hotkey = Key.F1)] public bool GodMode;
        [Toggle] public bool Plain;
        [Button("Save spot", Hotkey = Key.F5)] public void SaveSpot() { }
    }

    private sealed class Both
    {
        [Button("Wipe", Confirm = true, Hotkey = Key.F9)] public void Wipe() { }
    }

    private static List<Row> RowsOf(object settings) => MenuModel.Build(settings).AllRows.ToList();

    [Fact]
    public void Only_rows_with_a_hotkey_get_one()
    {
        var rows = RowsOf(new Sample());
        Assert.Equal(Key.F1, rows[0].Hotkey!.Key);
        Assert.Null(rows[1].Hotkey);
        Assert.Equal(Key.F5, rows[2].Hotkey!.Key);
    }

    private sealed class MenuKeyClash
    {
        [Toggle(Hotkey = Key.Insert)] public bool Trigger;
    }

    private sealed class PanicKeyClash
    {
        [Button("Wipe", Hotkey = Key.End)] public void Wipe() { }
    }

    [Fact]
    public void A_default_hotkey_equal_to_the_menu_or_panic_key_names_the_member()
    {
        var menu = Assert.Throws<InvalidOperationException>(() => MenuSetup.Build(new MenuKeyClash(), new LaniakeaOptions()));
        Assert.Contains("MenuKeyClash.Trigger", menu.Message);
        Assert.Contains("menu key", menu.Message);

        var panic = Assert.Throws<InvalidOperationException>(() => MenuSetup.Build(new PanicKeyClash(), new LaniakeaOptions { PanicKey = Key.End }));
        Assert.Contains("PanicKeyClash.Wipe", panic.Message);
        Assert.Contains("panic key", panic.Message);
    }

    [Fact]
    public void A_hotkey_that_is_neither_key_builds()
    {
        var setup = MenuSetup.Build(new Sample(), new LaniakeaOptions());
        Assert.NotNull(setup);
    }

    [Fact]
    public void Confirm_and_hotkey_together_are_rejected()
    {
        var error = Assert.Throws<InvalidOperationException>(() => MenuModel.Build(new Both()));
        Assert.Contains("Confirm and a Hotkey", error.Message);
    }

    [Fact]
    public void Fires_once_per_press_and_not_while_paused()
    {
        var hotkey = new Hotkey(Key.F1);
        Assert.True(hotkey.Pressed(true, false));
        Assert.False(hotkey.Pressed(true, false));   // still held
        Assert.False(hotkey.Pressed(false, false));
        Assert.False(hotkey.Pressed(true, true));    // paused (typing)
        Assert.False(hotkey.Pressed(false, false));
        Assert.True(hotkey.Pressed(true, false));
    }

    [Fact]
    public void A_key_just_bound_waits_for_its_next_press()
    {
        var hotkey = new Hotkey(Key.F1);
        hotkey.Key = Key.F2;
        Assert.False(hotkey.Pressed(true, false));   // F2 still held from binding it
        Assert.False(hotkey.Pressed(false, false));
        Assert.True(hotkey.Pressed(true, false));
    }

    [Fact]
    public void Saved_beside_the_value_and_read_back()
    {
        var rows = RowsOf(new Sample());
        rows[0].Hotkey!.Key = Key.G;
        var json = SettingsJson.Write(rows);
        Assert.Equal("G", json["GodMode.hotkey"]!.GetValue<string>());
        Assert.Equal("F5", json["SaveSpot.hotkey"]!.GetValue<string>());

        var fresh = RowsOf(new Sample());
        SettingsJson.Read(fresh, json);
        Assert.Equal(Key.G, fresh[0].Hotkey!.Key);
    }

    [Fact]
    public void A_broken_saved_key_keeps_the_default()
    {
        var rows = RowsOf(new Sample());
        SettingsJson.Read(rows, new System.Text.Json.Nodes.JsonObject { ["GodMode.hotkey"] = "Banana", ["SaveSpot.hotkey"] = 12 });
        Assert.Equal(Key.F1, rows[0].Hotkey!.Key);
        Assert.Equal(Key.F5, rows[2].Hotkey!.Key);
    }
}

public class CardEnableIfTests
{
    private sealed class Sample
    {
        [Section("Aim", EnableIf = nameof(Enabled))]
        [Toggle] public bool Enabled;
        [Slider(0, 180)] public float Fov = 40;
        [Section("Other")]
        [Toggle] public bool Free;
    }

    [Fact]
    public void Card_EnableIf_locks_every_row_but_its_own_switch()
    {
        var settings = new Sample();
        var rows = MenuModel.Build(settings).AllRows.ToList();
        Assert.True(rows[0].Enabled);      // Enabled itself
        Assert.False(rows[1].Enabled);     // Fov
        Assert.True(rows[2].Enabled);      // another card
        settings.Enabled = true;
        Assert.True(rows[1].Enabled);
    }

    private sealed class Outer
    {
        [Page("Aim")] public Sample Aim = new();
    }

    [Fact]
    public void The_switch_stays_usable_on_a_nested_settings_page_too()
    {
        var rows = MenuModel.Build(new Outer()).AllRows.ToList();
        Assert.True(rows[0].Enabled);
        Assert.False(rows[1].Enabled);
    }
}
