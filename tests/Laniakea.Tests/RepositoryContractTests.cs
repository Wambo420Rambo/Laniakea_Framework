using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Laniakea.Configs;
using Laniakea.Lists;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Tests;

public sealed class RepositoryContractTests
{
    public sealed class KeyItem
    {
        [Keybind] public Bind Key = new(Laniakea.Key.None, BindMode.Hold);
    }

    public sealed class DictionarySettings
    {
        [Saved] public Dictionary<string, KeyItem> Items = new() { ["one"] = new() { Key = new(Key.F, BindMode.Toggle) } };
    }

    public sealed class NestedKeyItem { public KeyItem Nested = new(); }
    public sealed class NestedKeySettings
    {
        [Saved] public List<NestedKeyItem> Items = [new() { Nested = new() { Key = new(Key.F) } }];
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"Nested\":null}")]
    public void An_omitted_nested_object_does_not_reset_its_keybind(string item)
    {
        var settings = new NestedKeySettings();
        var model = MenuModel.Build(settings);
        var sharing = new ConfigSharing(() => model.AllRows, "review");
        var json = JsonNode.Parse("{\"Items\":[" + item + "]}")!.AsObject();
        sharing.Apply(sharing.Prepare(json));
        Assert.Equal(Key.F, settings.Items[0].Nested.Key.Key);
    }

    [Fact]
    public void Dictionary_config_without_keys_preserves_existing_bind()
    {
        var settings = new DictionarySettings();
        var model = MenuModel.Build(settings);
        var sharing = new ConfigSharing(() => model.AllRows, "review");
        Assert.Null(sharing.Read(sharing.ToCode(false), out var json));
        sharing.Apply(sharing.Prepare(json));
        Assert.Equal(Key.F, settings.Items["one"].Key.Key);
    }

    [Fact]
    public void Dictionary_config_with_keys_still_imports()
    {
        var settings = new DictionarySettings();
        var model = MenuModel.Build(settings);
        var sharing = new ConfigSharing(() => model.AllRows, "review");
        Assert.Null(sharing.Read(sharing.ToCode(true), out var json));
        settings.Items["one"].Key = new(Key.G);
        Assert.Equal(1, sharing.Apply(sharing.Prepare(json)));
        Assert.Equal((Key.F, BindMode.Toggle), (settings.Items["one"].Key.Key, settings.Items["one"].Key.Mode));
    }

    public sealed class Renamed
    {
        [JsonPropertyName("renamed"), Slider(0, 100)] public float Value;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bridge_alias_reads_CLR_name_with_generated_metadata(bool reflection)
    {
        MenuModel.Build(new Renamed());
        Assert.True(Shapes.IsGenerated(typeof(Renamed)));
        var options = ValueJson.Make(bridge: true, reflection);
        var info = ValueJson.Info<Renamed>(options);
        var result = JsonSerializer.Deserialize("{\"Value\":25}", info);
        Assert.Equal(25f, result!.Value);
        Assert.Equal("{\"renamed\":25}", JsonSerializer.Serialize(result, info));
    }

    public sealed class Item
    {
        [Slider(0, 100)] public float X;
        [Section("Nested")] public Details Nested = new();
    }
    public sealed class Details
    {
        [Slider(0, 100)] public float X;
        public int Untracked;
    }
    public sealed class ItemsSettings { [ListOf(typeof(Item))] public List<Item> Items = [new(), new()]; }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Settling_item_edit_preserves_unreported_membership_change(bool swap)
    {
        var settings = new ItemsSettings();
        var original = settings.Items[1];
        var model = MenuModel.Build(settings);
        var owner = Assert.Single(model.AllRows);
        var entry = new ListEntry(settings.Items[0], owner, "review", 0, null);
        var leaf = entry.Rows.Single(r => r.Member!.Name == "X");
        var changes = new ChangeTracker(model.AllRows, null);
        changes.Track(leaf);
        if (swap) (settings.Items[0], settings.Items[1]) = (settings.Items[1], settings.Items[0]);
        else settings.Items[1] = new Item();
        ((Item)entry.Item).X = 25;
        Assert.Single(changes.Check(ChangeReason.User, [leaf]));
        Assert.Contains(changes.Check(ChangeReason.User), c => c.Name == "Items");
        changes.Undo();
        Assert.Same(original, settings.Items[1]);
    }

    [Fact]
    public void Editing_a_nested_member_does_not_swallow_its_untracked_sibling()
    {
        var settings = new ItemsSettings();
        var model = MenuModel.Build(settings);
        var owner = Assert.Single(model.AllRows);
        var entry = new ListEntry(settings.Items[0], owner, "review", 0, null);
        var leaf = entry.Rows.Single(r => r.Member!.Name == "Nested.X");
        var changes = new ChangeTracker(model.AllRows, null);
        changes.Track(leaf);
        settings.Items[0].Nested.Untracked = 42;
        settings.Items[0].Nested.X = 25;
        Assert.Single(changes.Check(ChangeReason.User, [leaf]));
        Assert.Contains(changes.Check(ChangeReason.User), c => c.Name == "Items");
    }

    [Theory]
    [InlineData("79228162514264337593543950335%")]
    [InlineData("-79228162514264337593543950335%")]
    [InlineData("922337203685477580750%")]
    [InlineData("-922337203685477580860%")]
    public void Integer_percent_slider_rejects_out_of_range_text_without_throwing(string text)
    {
        var range = new SliderRange(0, 100, 1, "0%", "");
        Assert.False(range.TryParseWhole(text, out _));
        Assert.True(range.TryParseWhole("2500%", out var value));
        Assert.Equal(25, value);
    }

    [Theory]
    [InlineData(0, 6, 4)]
    [InlineData(-5, 1, 4)]
    [InlineData(0, 10, 6)]
    [InlineData(0, 10, 4)]
    public void Integer_slider_step_can_reach_upper_endpoint(int min, int max, long step)
    {
        var snap = typeof(SliderView).GetMethod("SnapWhole", BindingFlags.NonPublic | BindingFlags.Static)!;
        Assert.Equal(max, (int)snap.Invoke(null, new object[] { (double)max, min, max, step })!);
    }

    [Fact]
    public void Float_slider_step_can_reach_upper_endpoint()
    {
        var range = new SliderRange(0, 10, 4, null, "");
        Assert.Equal(10, range.Snap(10));
        Assert.Equal(10, range.At(1));
    }
}
