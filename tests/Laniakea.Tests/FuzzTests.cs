using System.Text;
using System.Text.Json.Nodes;
using Laniakea.Bridge;
using Laniakea.Configs;
using Laniakea.Theming;

namespace Laniakea.Tests;

/// <summary>
/// Random and broken input for everything that reads text from outside
/// (the bridge pipe, share codes, theme files). Seeded, so a failure repeats.
/// None of these may throw or hang; they return false or a message.
/// </summary>
public sealed class FuzzTests
{
    private const int Rounds = 3000;
    private static readonly string Alphabet = "{}[]\",:\\\t\r\n -+.0123456789eEtrufalsné中xyz=_/";

    private static string Noise(Random random, int max)
    {
        var text = new StringBuilder();
        var length = random.Next(max);
        for (var i = 0; i < length; i++)
        {
            switch (random.Next(16))
            {
                case 0: text.Append((char)random.Next(0x20, 0xD7FF)); break;
                case 1: text.Append("\U0001F600"); break; // a whole surrogate pair, never half of one
                default: text.Append(Alphabet[random.Next(Alphabet.Length)]); break;
            }
        }
        return text.ToString();
    }

    [Fact]
    public void Wire_lines_round_trip_any_fields()
    {
        var random = new Random(301);
        for (var round = 0; round < Rounds; round++)
        {
            var fields = new string[random.Next(1, 6)];
            for (var i = 0; i < fields.Length; i++) fields[i] = Noise(random, 40);
            var line = Wire.Line(fields);
            Assert.DoesNotContain('\n', line);
            Assert.Equal(fields, Wire.Split(line));
        }
    }

    [Fact]
    public void The_game_sides_value_parser_takes_any_text_without_throwing()
    {
        var random = new Random(304);
        for (var round = 0; round < Rounds; round++)
        {
            var text = Noise(random, 60);
            Values.TryParse(text, out int _);
            Values.TryParse(text, out float _);
            Values.TryParse(text, out bool _);
            Values.TryParse(text, out DayOfWeek _);
            Values.TryParse(text, out System.Numerics.Vector3 _);
            Values.TryParse(text, out decimal _);
            Values.TryParse(text, out List<int>? _);
            Values.TryParse(text, out string[]? _);
        }
    }

    [Fact]
    public void Wire_split_takes_any_text()
    {
        var random = new Random(302);
        for (var round = 0; round < Rounds; round++)
            Assert.NotEmpty(Wire.Split(Noise(random, 200)));
        Assert.Equal(["a\\"], Wire.Split("a\\"));
    }

    [Fact]
    public void The_framer_gives_back_the_same_lines_however_the_bytes_are_cut()
    {
        var random = new Random(303);
        for (var round = 0; round < 300; round++)
        {
            var lines = Enumerable.Range(0, random.Next(1, 20)).Select(_ => Noise(random, 300).Replace("\n", "").Replace("\r", "")).ToList();
            var bytes = Encoding.UTF8.GetBytes(string.Concat(lines.Select(l => l + (random.Next(2) == 0 ? "\n" : "\r\n"))));
            var framer = new LineFramer();
            var seen = new List<string>();
            for (var at = 0; at < bytes.Length;)
            {
                var count = Math.Min(random.Next(1, 64), bytes.Length - at);
                framer.Append(bytes[at..(at + count)], count);
                at += count;
                while (framer.TryTake(out var line)) seen.Add(line);
            }

            Assert.Equal(lines, seen);
        }
    }

    [Fact]
    public void Bridge_values_never_throw_on_garbage()
    {
        var random = new Random(304);
        for (var round = 0; round < Rounds; round++)
        {
            var text = Noise(random, 120);
            BridgeText.TryParse(text, out int _);
            BridgeText.TryParse(text, out float _);
            BridgeText.TryParse(text, out System.Numerics.Vector3 _);
            BridgeText.TryParse(text, out DayOfWeek _);
            BridgeText.TryParse(text, out List<int> _);
            BridgeText.TryParse(text, out string[] _);
            BridgeText.TryParse(text, out List<List<float>> _);
        }
    }

    [Theory]
    [InlineData("[")]
    [InlineData("[{\"a\":")]
    public void Deeply_nested_lists_are_refused_instead_of_overflowing_the_stack(string open)
    {
        // A hostile game could send this as a "put"; without a depth limit the menu process would crash.
        var deep = string.Concat(Enumerable.Repeat(open, 200_000));
        Assert.False(BridgeText.TryParse(deep, out List<int> _));
        var ok = string.Concat(Enumerable.Repeat("[", 10)) + "1" + new string(']', 10);
        Assert.False(BridgeText.TryParse(ok, out List<int> _)); // the wrong shape, but read without trouble
        Assert.True(BridgeText.TryParse("[[1,2],[3]]", out List<List<int>> nested));
        Assert.Equal(3, nested[1][0]);
    }

    [Fact]
    public void Share_codes_never_throw_on_garbage_or_damage()
    {
        var random = new Random(305);
        var good = ShareCode.Encode(ShareCode.ConfigPrefix, "Fuzz", new JsonObject { ["Fov"] = 90, ["Name"] = "x" });
        Assert.Null(ShareCode.Decode(ShareCode.ConfigPrefix, "Fuzz", good, out _));
        for (var round = 0; round < Rounds; round++)
        {
            var damaged = new StringBuilder(good);
            for (var hits = random.Next(1, 4); hits > 0; hits--)
                damaged[random.Next(damaged.Length)] = Alphabet[random.Next(Alphabet.Length)];
            ShareCode.Decode(ShareCode.ConfigPrefix, "Fuzz", damaged.ToString(), out _);
            ShareCode.Decode(ShareCode.ConfigPrefix, "Fuzz", good[..random.Next(good.Length)], out _);
            Assert.NotNull(ShareCode.Decode(ShareCode.ConfigPrefix, "Fuzz", Noise(random, 200), out _));
        }
    }

    [Fact]
    public void Broken_theme_files_are_reported_never_thrown()
    {
        var random = new Random(306);
        var folder = Path.Combine(Path.GetTempPath(), $"laniakea-fuzz-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var valid = "{ \"name\": \"Fuzz\", \"accent\": \"#ff8800\", \"cardRadius\": 6 }";
            for (var i = 0; i < 60; i++)
            {
                var text = i % 2 == 0 ? Noise(random, 400) : valid[..random.Next(valid.Length)];
                File.WriteAllText(Path.Combine(folder, $"t{i}.json"), text);
            }

            var problems = new List<string>();
            var registry = new ThemeRegistry(Themes.Dark, null, folder, problems.Add);
            registry.Reload();
            Assert.NotEmpty(problems);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
