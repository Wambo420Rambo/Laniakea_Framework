using System.Numerics;
using System.Text.Json;
using Laniakea.Bridge;
using Laniakea.Persistence;

namespace Laniakea.Tests;

/// <summary>
/// The menu (BridgeText) and the game (Laniakea.Bridge's Values) each
/// implement the bridge's value text. Every supported type goes both ways
/// here, so the two can't drift apart unnoticed.
/// </summary>
public sealed class BridgeFormatTests
{
    public enum Mode { Easy, Hard }

    public sealed class Point
    {
        public string Name = "";
        public float X;
        public Mode Mode;
    }

    public static TheoryData<object> Values() => new()
    {
        42, -7L, 0.25f, 1.5e-3, true, false, "text with spaces, commas, \"quotes\" and é", "", Mode.Hard,
        new Vector2(1, -2.5f), new Vector3(0.1f, 0.2f, 0.3f), new Vector4(1, 0.5f, 0.25f, 0),
        new List<int> { 1, 2, 3 }, new List<float> { 0.5f, -1 }, new List<string> { "a", "b \"c\"", "ü" }, new[] { "x", "y" },
        new List<Mode> { Mode.Easy, Mode.Hard }, new List<List<int>> { new() { 1 }, new() { 2, 3 } },
        new List<Point> { new() { Name = "Home", X = 2, Mode = Mode.Hard } }, new List<int>(),
    };

    [Theory]
    [MemberData(nameof(Values))]
    public void Menu_text_reads_back_on_the_game_side_and_game_text_on_the_menu_side(object value)
    {
        var type = value.GetType();

        var fromMenu = BridgeText.Format(value);
        Assert.True(GameParse(type, fromMenu, out var onGame), $"game side can't read the menu's \"{fromMenu}\"");
        Assert.Equal(Text(value), Text(onGame));

        var fromGame = Laniakea.Bridge.Values.Format(value);
        Assert.True(BridgeText.TryParse(type, fromGame, out var onMenu), $"menu side can't read the game's \"{fromGame}\"");
        Assert.Equal(Text(value), Text(onMenu));
    }

    [Theory]
    [InlineData(typeof(int), "4.5")]
    [InlineData(typeof(bool), "yes")]
    [InlineData(typeof(Mode), "Medium")]
    [InlineData(typeof(Vector2), "1")]
    [InlineData(typeof(List<int>), "[1,")]
    public void Both_sides_refuse_the_same_bad_text(Type type, string text)
    {
        Assert.False(GameParse(type, text, out _));
        Assert.False(BridgeText.TryParse(type, text, out _));
    }

    private static bool GameParse(Type type, string text, out object? value)
    {
        var parse = typeof(Laniakea.Bridge.Values).GetMethods().Single(m => m.Name == "TryParse" && m.IsGenericMethodDefinition).MakeGenericMethod(type);
        var arguments = new object?[] { text, null };
        var ok = (bool)parse.Invoke(null, arguments)!;
        value = arguments[1];
        return ok;
    }

    // Both values as the settings file would write them: same text, same value.
    private static string Text(object? value) => value is null ? "null" : JsonSerializer.Serialize(value, ValueJson.Options.GetTypeInfo(value.GetType()));
}
