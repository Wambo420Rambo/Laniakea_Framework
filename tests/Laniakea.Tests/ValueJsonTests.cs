using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Laniakea.Bridge;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Tests;

/// <summary>
/// Source generator, stage 2: saved values are written from generated metadata
/// (no reflection), and the JSON is exactly what System.Text.Json's reflection wrote.
/// </summary>
public sealed class ValueJsonTests
{
    public enum Speed { Slow, Fast }

    [Flags]
    public enum Parts { None = 0, Head = 1, Body = 2, Legs = 4 }

    public class PointBase
    {
        public int Id = 3;
        public string Tag { get; set; } = "base";
    }

    public sealed class Point : PointBase
    {
        public string Name { get; set; } = "Home \"é\" <b>";
        public float X = 1.5f;
        public Vector2 At = new(1, 2.25f);
        public Vector4 Tint = new(1, 0.5f, 0, 1);
        public Speed Speed = Speed.Fast;
        public Parts Parts = Parts.Head | Parts.Legs;
        public Speed Odd = (Speed)7;
        public TimeSpan Wait = TimeSpan.FromSeconds(3);
        public TimeOnly At9 = new(9, 30);
        public int? Maybe = 4;
        public readonly int Fixed = 9;
        public string Private { get; private set; } = "p";
        public int ReadOnly => 5;
        [JsonIgnore] public int Skipped = 1;
        [JsonPropertyName("renamed")] public int Renamed = 2;
        public List<int> Numbers = [1, 2];
        public Dictionary<string, float> Weights = new() { ["a"] = 0.25f };
    }

    public sealed class Holder
    {
        public Point Inner = new();
        public string? Nothing;
        public Point[] Many = [new()];
    }

    public class PersistedBase
    {
        public int Score = 9;
    }

    public sealed class PrivateNameHider : PersistedBase
    {
        private new int Score = 123;
        public int DerivedValue = 3;
        public int ReadPrivate() => Score;
    }

    public class RenamedBase
    {
        [JsonPropertyName("base_amount")] public int Amount = 11;
        public int SameName = 13;
        public int FieldToProperty = 14;
        public virtual int Overridden { get; set; } = 15;
        public virtual int IgnoredOverride { get; set; } = 16;
        public int WriteOnlyValue;
    }

    public sealed class RenamedDerived : RenamedBase
    {
        [Toggle] public bool Enabled;
        [JsonPropertyName("current_amount")] public new int Amount = 21;
        public new int SameName = 23;
        public new int FieldToProperty { get; set; } = 24;
        public override int Overridden { get; set; } = 25;
        [JsonIgnore] public override int IgnoredOverride { get; set; } = 26;
        public int WriteOnly { set => WriteOnlyValue = value; }
    }

    public sealed class InitOnly
    {
        public string Name { get; init; } = "x";
    }

    public sealed record Positional(string Name, int Count = 3)
    {
        public required float Weight { get; set; }
    }

    public sealed class WithConverter
    {
        [JsonInclude] internal int Hidden = 4;
    }

    public sealed class Collections
    {
        public HashSet<string> Tags = ["a", "b"];
        public IReadOnlyList<int> Ranks = [1, 2];
        public IList<Speed> Speeds = [Speed.Fast];
        public Dictionary<Speed, int> BySpeed = new() { [Speed.Fast] = 2 };
        public IReadOnlyDictionary<int, string> Names = new Dictionary<int, string> { [7] = "seven" };
        public long? Big = 5;
        public Speed? Maybe = Speed.Slow;
        public Vector2? At;
        public DateTime? When = new(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc);
    }

    public sealed class JsonSettings
    {
        [Saved] public List<Point> Points = [new(), new() { X = 3 }];
        [Saved] public Dictionary<string, Point> Named = new() { ["a"] = new() };
        [Saved] public Holder Holder = new();
        [Saved] public InitOnly Init = new();
        [Saved] public PrivateNameHider HiddenName = new();
        [Saved] public RenamedDerived RenamedMembers = new();
        [Saved] public List<Positional> Records = [new("a") { Weight = 1.5f }];
        [Saved] public Collections More = new();
        [Saved] public WithConverter Odd = new();
        [Saved] public List<Speed> Speeds = [Speed.Slow, Speed.Fast];
        [Toggle] public bool On;
    }

    private static readonly JsonSerializerOptions ByReflection = new()
    {
        IncludeFields = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly JsonSerializerOptions GeneratedOnly = ValueJson.Make(bridge: false, reflection: false);

    [Fact]
    public void Data_classes_held_by_saved_members_get_a_generated_shape()
    {
        Assert.True(Shapes.IsGenerated(typeof(Point)));
        Assert.True(Shapes.IsGenerated(typeof(Holder)));
        Assert.IsType<ListOps<Point>>(TypeOps.Registered(typeof(List<Point>)));
        Assert.IsType<DictionaryOps<string, Point>>(TypeOps.Registered(typeof(Dictionary<string, Point>)));
        Assert.IsType<ArrayOps<Point>>(TypeOps.Registered(typeof(Point[])));
        Assert.NotNull(TypeOps.Registered(typeof(Speed)));
    }

    [Theory]
    [InlineData(typeof(Point))]
    [InlineData(typeof(Holder))]
    [InlineData(typeof(List<Point>))]
    [InlineData(typeof(Dictionary<string, Point>))]
    [InlineData(typeof(List<Speed>))]
    [InlineData(typeof(InitOnly))]
    [InlineData(typeof(List<Positional>))]
    [InlineData(typeof(Collections))]
    public void Generated_metadata_writes_what_reflection_wrote_and_reads_it_back(Type type)
    {
        var value = Sample(type);
        var expected = JsonSerializer.Serialize(value, type, ByReflection);
        var written = JsonSerializer.Serialize(value, GeneratedOnly.GetTypeInfo(type)); // throws if any part needed reflection
        Assert.Equal(expected, written);
        Assert.Equal(expected, JsonSerializer.Serialize(value, ValueJson.Options.GetTypeInfo(type)));

        var back = JsonSerializer.Deserialize(written, GeneratedOnly.GetTypeInfo(type));
        Assert.Equal(expected, JsonSerializer.Serialize(back, ByReflection.GetTypeInfo(type)));
    }

    [Fact]
    public void A_private_derived_member_does_not_hide_a_persisted_public_base_member()
    {
        var value = new PrivateNameHider { Score = 12 };
        var generated = GeneratedOnly.GetTypeInfo(typeof(PrivateNameHider));
        var json = JsonSerializer.Serialize(value, generated);
        Assert.Equal(JsonSerializer.Serialize(value, ByReflection), json);
        var back = Assert.IsType<PrivateNameHider>(JsonSerializer.Deserialize(json, generated));
        Assert.Equal(12, ((PersistedBase)back).Score);
        Assert.Equal(123, back.ReadPrivate());
    }

    [Fact]
    public void Generated_json_preserves_distinct_wire_names_and_the_runtime_collision_rules()
    {
        var value = new RenamedDerived();
        var generated = GeneratedOnly.GetTypeInfo(typeof(RenamedDerived));
        var json = JsonSerializer.Serialize(value, generated);
        Assert.Equal(JsonSerializer.Serialize(value, ByReflection), json);
        Assert.Equal(json, ValueJson.Write(value)!.ToJsonString());
        using var document = JsonDocument.Parse(json);
        Assert.Equal(11, document.RootElement.GetProperty("base_amount").GetInt32());
        Assert.Equal(21, document.RootElement.GetProperty("current_amount").GetInt32());
        Assert.Equal(23, document.RootElement.GetProperty("SameName").GetInt32());
        Assert.Equal(24, document.RootElement.GetProperty("FieldToProperty").GetInt32());
        Assert.Equal(25, document.RootElement.GetProperty("Overridden").GetInt32());
        Assert.False(document.RootElement.TryGetProperty("IgnoredOverride", out _));
        var input = """{"base_amount":31,"current_amount":41,"WriteOnly":51}""";
        var back = Assert.IsType<RenamedDerived>(JsonSerializer.Deserialize(input, generated));
        Assert.Equal(31, ((RenamedBase)back).Amount);
        Assert.Equal(41, back.Amount);
        Assert.Equal(51, back.WriteOnlyValue);
    }

    [Fact]
    public void A_class_with_json_features_the_generator_does_not_copy_is_an_error_without_reflection()
    {
        var error = Assert.Throws<NotSupportedException>(() => GeneratedOnly.GetTypeInfo(typeof(WithConverter)));
        Assert.Contains("WithConverter", error.Message);
        Assert.Equal("{\"Hidden\":4}", JsonSerializer.Serialize(new WithConverter(), ValueJson.Options.GetTypeInfo(typeof(WithConverter)))); // normal build: reflection
    }

    [Fact]
    public void A_required_member_missing_from_the_json_is_refused_like_reflection_does() =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("[{\"Name\":\"a\"}]", GeneratedOnly.GetTypeInfo(typeof(List<Positional>))));

    [Theory]
    [InlineData("\"fast\"", Speed.Fast)]
    [InlineData("1", Speed.Fast)]
    [InlineData("7", (Speed)7)]
    public void Enums_read_names_in_any_case_and_numbers(string json, Speed expected) =>
        Assert.Equal(expected, JsonSerializer.Deserialize(json, ValueJson.Info<Speed>(GeneratedOnly)));

    [Fact]
    public void A_saved_settings_class_round_trips_through_the_settings_json()
    {
        var settings = new JsonSettings();
        settings.Points[1].X = 42;
        settings.Speeds.Add(Speed.Slow);
        var model = MenuModel.Build(settings);
        var json = SettingsJson.Write(model.AllRows);
        var fresh = new JsonSettings { Points = [], Speeds = [] };
        SettingsJson.Read(MenuModel.Build(fresh).AllRows, json);
        Assert.Equal(42, fresh.Points[1].X);
        Assert.Equal([Speed.Slow, Speed.Fast, Speed.Slow], fresh.Speeds);
        Assert.Equal(json.ToJsonString(), SettingsJson.Write(MenuModel.Build(fresh).AllRows).ToJsonString());
    }

    [Fact]
    public void Bridge_lists_are_readable_json_the_game_side_reads()
    {
        var text = BridgeText.Format(new List<string> { "é <b>" });
        Assert.Equal("[\"é <b>\"]", text);
        Assert.True(BridgeText.TryParse("[{\"name\":\"A\",\"x\":2}]", out List<Point> points)); // any letter case, as the game writes them
        Assert.Equal(("A", 2f), (points[0].Name, points[0].X));
        Assert.True(BridgeText.TryParse(typeof(List<Speed>), "[\"Fast\"]", out var speeds));
        Assert.Equal([Speed.Fast], (List<Speed>)speeds!);
    }

    private static object Sample(Type type) => type switch
    {
        _ when type == typeof(List<Point>) => new List<Point> { new(), new() { X = -2 } },
        _ when type == typeof(Dictionary<string, Point>) => new Dictionary<string, Point> { ["one"] = new() },
        _ when type == typeof(List<Speed>) => new List<Speed> { Speed.Fast, (Speed)9 },
        _ when type == typeof(List<Positional>) => new List<Positional> { new("x", 9) { Weight = 2 } },
        _ => Activator.CreateInstance(type)!,
    };
}
