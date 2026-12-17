using System.Text.Json.Nodes;
using Laniakea.Persistence;

namespace Laniakea.Tests;

public sealed class ConfigMigrationShapeTests
{
    [Fact]
    public void Named_and_pasted_json_can_upgrade_an_explicitly_versioned_older_shape()
    {
        var calls = 0;
        JsonObject Upgrade(JsonObject document, int from)
        {
            calls++;
            Assert.Equal(1, from);
            return new JsonObject { ["settings"] = document["legacy"]?.DeepClone() };
        }

        string? Read(string json, out JsonObject settings) =>
            Migration.ReadConfigSettings(JsonNode.Parse(json)!.AsObject(), 2, Upgrade, out settings);

        Assert.NotNull(Read("""{"anything":1}""", out _));
        Assert.NotNull(Read("""{"version":2,"legacy":{"Value":5}}""", out _));
        Assert.NotNull(Read("""{"version":3,"legacy":{"Value":5}}""", out _));
        Assert.Equal(0, calls);
        Assert.Null(Read("""{"version":1,"legacy":{"Value":5}}""", out var settings));
        Assert.Equal(5, settings["Value"]!.GetValue<int>());
        Assert.NotNull(Read("""{"version":1,"legacy":"invalid"}""", out _));
        Assert.Equal(2, calls);
    }
}
