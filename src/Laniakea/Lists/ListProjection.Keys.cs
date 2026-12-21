using System.Text.Json.Nodes;

namespace Laniakea.Lists;

internal sealed partial class ListProjection
{
    /// <summary>
    /// True when a code omits keys: replacing the value would reset those keybinds.
    /// </summary>
    public bool LacksKeys(JsonNode? json) => _unavailable || LacksKeys(_root, json);

    private bool LacksKeys(Type type, JsonNode? json)
    {
        if (!_shapes.TryGetValue(type, out var shape) || (shape.Protected & ListTransfer.CodeWithoutKeys) == 0) return false;
        if (json is null) return true; // omitting a containing object also omits its keys
        if (json is JsonArray array)
            return shape.Element is { } element && array.Any(item => LacksKeys(element, item));
        if (json is not JsonObject obj) return false;
        if (shape.Element is { } valueType) // dictionaries encode their values as object properties
            return obj.Any(pair => LacksKeys(valueType, pair.Value));
        foreach (var (name, mask) in shape.Fields)
            if ((mask & ListTransfer.CodeWithoutKeys) != 0 && (mask & ListTransfer.Code) == 0 && !obj.ContainsKey(name))
                return true;
        foreach (var (name, child) in shape.Named)
            if (LacksKeys(child, obj[name])) return true;
        return false;
    }
}
