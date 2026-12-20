using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Laniakea.Bridge;
using Laniakea.Configs;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Tests;

public sealed class RoundTripContractTests
{
    public sealed class Data
    {
        [JsonPropertyName("number")] public int Number;
        public float Ratio;
        public string Text = "";
        public byte[] Bytes = [];
        public Dictionary<string, int> Map = [];
        public HashSet<int> Tags = [];
    }

    public sealed class Settings
    {
        [Saved] public List<Data> Rows = [];
        [Saved] public int? Optional;
        [Text] public string Text = "";
    }

    private static Settings Next(Random random) => new()
    {
        Rows = Enumerable.Range(0, random.Next(1, 5)).Select(_ => new Data
        {
            Number = (int)random.NextInt64(int.MinValue, (long)int.MaxValue + 1),
            Ratio = (float)((random.NextDouble() - 0.5) * 1e30),
            Text = "ä中😀\"\\\r\n\t" + random.Next(),
            Bytes = Enumerable.Range(0, random.Next(20)).Select(_ => (byte)random.Next(256)).ToArray(),
            Map = new() { ["ä\"\\"] = random.Next(), ["中"] = random.Next() },
            Tags = [random.Next(20), random.Next(20), random.Next(20)],
        }).ToList(),
        Optional = random.Next(2) == 0 ? null : random.Next(),
        Text = "ä中😀\"\\\r\n\t" + random.Next(),
    };

    [Theory]
    [InlineData(104729)]
    [InlineData(130363)]
    [InlineData(155921)]
    public void Generated_values_survive_disk_config_and_both_bridge_directions(int seed)
    {
        var random = new Random(seed);
        var generated = ValueJson.Make(bridge: false, reflection: false);
        for (var round = 0; round < 150; round++)
        {
            var source = Next(random);
            var model = MenuModel.Build(source);
            var saved = SettingsJson.Write(model.AllRows);
            var disk = new Settings { Optional = -1 };
            SettingsJson.Read(MenuModel.Build(disk).AllRows, saved);
            Same(source, disk, seed, round, "disk");

            var export = new ConfigSharing(() => model.AllRows, "roundtrip");
            Assert.Null(export.Read(export.ToCode(true), out var json));
            var imported = new Settings { Optional = -1 };
            var target = MenuModel.Build(imported);
            var import = new ConfigSharing(() => target.AllRows, "roundtrip");
            import.Apply(import.Prepare(json));
            Same(source, imported, seed, round, "config");

            var menuText = BridgeText.Format(source.Rows);
            Assert.True(Values.TryParse(menuText, out List<Data> game));
            Assert.True(BridgeText.TryParse(Values.Format(game), out List<Data> menu));
            Assert.True(JsonNode.DeepEquals(ValueJson.Write(source.Rows), ValueJson.Write(menu)), $"bridge seed={seed}, round={round}");

            var info = ValueJson.Info<List<Data>>(generated);
            var aot = JsonSerializer.Deserialize(JsonSerializer.Serialize(source.Rows, info), info);
            Assert.True(JsonNode.DeepEquals(ValueJson.Write(source.Rows), ValueJson.Write(aot)), $"generated seed={seed}, round={round}");
        }
    }

    private static void Same(Settings expected, Settings actual, int seed, int round, string path) =>
        Assert.True(JsonNode.DeepEquals(ValueJson.Write(expected), ValueJson.Write(actual)), $"{path} seed={seed}, round={round}");

    public sealed class HistorySettings
    {
        [Slider(-1000, 1000)] public int Number;
        [Text] public string Text = "";
    }

    [Theory]
    [InlineData(271)]
    [InlineData(811)]
    public void Random_batches_undo_and_redo_to_every_recorded_state(int seed)
    {
        var random = new Random(seed);
        for (var sequence = 0; sequence < 20; sequence++)
        {
            var settings = new HistorySettings();
            var model = MenuModel.Build(settings);
            var changes = new ChangeTracker(model.AllRows, null);
            var states = new List<(int Number, string Text)> { (0, "") };
            for (var step = 0; step < 20; step++)
            {
                settings.Number = random.Next(-1000, 1001);
                settings.Text = $"{sequence}/{step}:ä中😀";
                changes.CheckAndSettle(ChangeReason.Config); // each batch is one independent transaction
                states.Add((settings.Number, settings.Text));
            }
            for (var step = states.Count - 2; step >= 0; step--)
            {
                Assert.NotNull(changes.Undo());
                Assert.Equal(states[step], (settings.Number, settings.Text));
            }
            Assert.Null(changes.Undo());
            for (var step = 1; step < states.Count; step++)
            {
                Assert.NotNull(changes.Redo());
                Assert.Equal(states[step], (settings.Number, settings.Text));
            }
            Assert.Null(changes.Redo());
        }
    }
}
