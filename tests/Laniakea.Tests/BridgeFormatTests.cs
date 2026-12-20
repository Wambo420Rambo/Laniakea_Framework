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

    public sealed class PlayerId
    {
        public ulong Id;
        public long SignedCode { get; set; }
    }

    [Fact]
    public void Collection_ids_round_trip_between_both_bridge_implementations_exactly()
    {
        var ids = new List<PlayerId>
        {
            new() { Id = 9007199254740993UL, SignedCode = -9007199254740993L },
            new() { Id = ulong.MaxValue, SignedCode = long.MaxValue },
            new() { Id = 1UL << 63, SignedCode = long.MinValue },
        };
        var menuText = BridgeText.Format(ids);
        var gameText = Laniakea.Bridge.Values.Format(ids);
        // Both directions use JSON numbers, not quoted IDs or a new wire shape.
        foreach (var text in new[] { menuText, gameText })
        {
            using var json = JsonDocument.Parse(text);
            Assert.All(json.RootElement.EnumerateArray(), id =>
            {
                Assert.Equal(JsonValueKind.Number, id.GetProperty(nameof(PlayerId.Id)).ValueKind);
                Assert.Equal(JsonValueKind.Number, id.GetProperty(nameof(PlayerId.SignedCode)).ValueKind);
            });
        }

        Assert.True(GameParse(typeof(List<PlayerId>), menuText, out var fromMenu));
        Assert.True(BridgeText.TryParse(gameText, out List<PlayerId> fromGame));
        var expected = ids.Select(id => (id.Id, id.SignedCode)).ToArray();
        Assert.Equal(expected, Assert.IsType<List<PlayerId>>(fromMenu).Select(id => (id.Id, id.SignedCode)));
        Assert.Equal(expected, fromGame.Select(id => (id.Id, id.SignedCode)));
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

    public sealed class Link
    {
        public int Value;
        public Link? Next;
    }

    public sealed class Renamed
    {
        public int Score = 1;
        [System.Text.Json.Serialization.JsonPropertyName("Score")] public int Points { get; set; } = 2;
    }

    [Fact]
    public void Game_side_json_keeps_deep_values_and_writes_a_cycle_as_null()
    {
        var first = new Link { Value = 0 };
        var last = first;
        for (var i = 1; i < 20; i++) last = last.Next = new Link { Value = i };
        last.Next = first; // back to the start

        using var json = JsonDocument.Parse(Laniakea.Bridge.Values.Format(new List<Link> { first }));
        var node = json.RootElement[0];
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(i, node.GetProperty(nameof(Link.Value)).GetInt32());
            node = node.GetProperty(nameof(Link.Next));
        }
        Assert.Equal(JsonValueKind.Null, node.ValueKind);
    }

    [Fact]
    public void Game_side_json_stays_within_the_depth_both_readers_accept()
    {
        object value = 1;
        for (var i = 0; i < 100; i++) value = new List<object> { value };
        // The menu reads with System.Text.Json's default limit of 64; the game's reader has the same.
        using var json = JsonDocument.Parse(Laniakea.Bridge.Values.Format(value));
    }

    [Fact]
    public void Game_side_json_writes_each_name_once()
    {
        var text = Laniakea.Bridge.Values.Format(new List<Renamed> { new() });
        using var json = JsonDocument.Parse(text, new JsonDocumentOptions { AllowDuplicateProperties = false });
        Assert.Equal(1, json.RootElement[0].GetProperty("Score").GetInt32());
    }

    public sealed class Conditional
    {
        [System.Text.Json.Serialization.JsonIgnore] public int Hidden = 1;
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? Note;
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int Count;
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.Never)]
        public int Kept = 4;
    }

    [Fact]
    public void Game_side_json_follows_the_JsonIgnore_condition_like_System_Text_Json()
    {
        var empty = new Conditional();
        var full = new Conditional { Note = "x", Count = 3 };
        var serializer = new JsonSerializerOptions { IncludeFields = true };
        foreach (var item in new[] { empty, full })
            Assert.Equal("[" + JsonSerializer.Serialize(item, serializer) + "]",
                Laniakea.Bridge.Values.Format(new List<Conditional> { item }));
    }

    // Both values as the settings file would write them: same text, same value.
    private static string Text(object? value) => value is null ? "null" : JsonSerializer.Serialize(value, ValueJson.Options.GetTypeInfo(value.GetType()));
}
