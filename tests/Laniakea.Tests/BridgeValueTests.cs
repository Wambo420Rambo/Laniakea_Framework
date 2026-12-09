using System.Numerics;
using Laniakea.Bridge;

namespace Laniakea.Tests;

/// <summary>Colours, keybinds and lists cross the bridge as readable text.</summary>
public sealed class BridgeValueTests
{
    private sealed class Point
    {
        public string Name = "";
        public float X;
    }

    [Fact]
    public void Vectors_go_as_invariant_numbers_and_come_back()
    {
        var text = LaniakeaBridge.Text(new Vector4(1f, 0.5f, 0.25f, 1f));
        Assert.Equal("1,0.5,0.25,1", text);
        Assert.True(BridgeText.TryParse(text, out Vector4 back));
        Assert.Equal(new Vector4(1f, 0.5f, 0.25f, 1f), back);
        Assert.True(BridgeText.TryParse("3, 4", out Vector2 two));
        Assert.Equal(new Vector2(3, 4), two);
        Assert.False(BridgeText.TryParse("1,2", out Vector3 _));
    }

    [Fact]
    public void A_keybind_goes_as_its_key_and_mode_and_a_list_as_json()
    {
        Assert.Equal("Mouse4:Toggle", LaniakeaBridge.Text(new Bind(Key.Mouse4, BindMode.Toggle)));
        var json = LaniakeaBridge.Text(new List<Point> { new() { Name = "Home", X = 2 } });
        Assert.Equal("[{\"Name\":\"Home\",\"X\":2}]", json);
        Assert.Equal("Hard", LaniakeaBridge.Text(BridgeTests.Mode.Hard));
    }

    [Theory]
    [InlineData("Mouse4:Hold", "Mouse4", LinkBindMode.Hold)]
    [InlineData("F:Toggle", "F", LinkBindMode.Toggle)]
    [InlineData("Space:Always", "Space", LinkBindMode.Always)]
    [InlineData("None:Off", "None", LinkBindMode.Off)]
    public void A_bind_keeps_its_mode_on_the_wire(string text, string key, LinkBindMode mode)
    {
        Assert.True(LinkBind.TryParse(text, out var bind));
        Assert.Equal((key, mode), (bind.Key, bind.Mode));
        Assert.Equal(text, bind.ToString());
    }

    [Fact]
    public void An_old_key_only_value_reads_as_hold_and_junk_is_refused()
    {
        Assert.True(LinkBind.TryParse("F", out var old));
        Assert.Equal(("F", LinkBindMode.Hold), (old.Key, old.Mode));
        Assert.False(LinkBind.TryParse("F:Sideways", out _));
        Assert.False(LinkBind.TryParse(null, out _));
    }
}
