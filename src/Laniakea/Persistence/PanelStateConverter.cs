using System.Text.Json;
using System.Text.Json.Serialization;
using Laniakea.Panels;

namespace Laniakea.Persistence;

/// <summary>
/// A panel's saved place, written by hand so a trimmed or Native AOT app can save it:
/// the source generator only describes the app's own classes, never Laniakea's internal
/// structs. The JSON is what System.Text.Json's reflection wrote before
/// (<c>{"X":..,"Y":..,"W":..,"H":..,"Locked":..,"Visible":..,"Moved":..}</c>), so existing files still load;
/// a missing name keeps the constructor's default.
/// </summary>
internal sealed class PanelStateConverter : JsonConverter<PanelState>
{
    public override PanelState Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException("A panel is written as {\"X\":..}.");
        float x = 0, y = 0, w = 0, h = 0;
        bool locked = false, visible = true, moved = false;
        var comparison = options.PropertyNameCaseInsensitive ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString();
            reader.Read();
            if (Is(name, nameof(PanelState.X))) x = reader.GetSingle();
            else if (Is(name, nameof(PanelState.Y))) y = reader.GetSingle();
            else if (Is(name, nameof(PanelState.W))) w = reader.GetSingle();
            else if (Is(name, nameof(PanelState.H))) h = reader.GetSingle();
            else if (Is(name, nameof(PanelState.Locked))) locked = reader.GetBoolean();
            else if (Is(name, nameof(PanelState.Visible))) visible = reader.GetBoolean();
            else if (Is(name, nameof(PanelState.Moved))) moved = reader.GetBoolean();
            else reader.Skip();
        }

        if (reader.TokenType != JsonTokenType.EndObject) throw new JsonException();
        return new PanelState(x, y, w, h, locked, visible, moved);

        bool Is(string? name, string expected) => string.Equals(name, expected, comparison);
    }

    public override void Write(Utf8JsonWriter writer, PanelState value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber(nameof(PanelState.X), value.X);
        writer.WriteNumber(nameof(PanelState.Y), value.Y);
        writer.WriteNumber(nameof(PanelState.W), value.W);
        writer.WriteNumber(nameof(PanelState.H), value.H);
        writer.WriteBoolean(nameof(PanelState.Locked), value.Locked);
        writer.WriteBoolean(nameof(PanelState.Visible), value.Visible);
        writer.WriteBoolean(nameof(PanelState.Moved), value.Moved);
        writer.WriteEndObject();
    }
}
