using System.Numerics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Laniakea.Theming;

/// <summary>
/// Themes as JSON: a name, a parent, and only what differs from the parent.
/// <code>{ "name": "Ocean", "parent": "Midnight", "Accent": "#33AAFF", "CardRadius": 8, "Toggle": { "Width": 36 } }</code>
/// Reading never throws for a bad value: unknown names are skipped, a value
/// that doesn't fit keeps the parent's, and each problem is reported with its line.
/// </summary>
internal static class ThemeJson
{
    public sealed record Header(string Name, string? Parent);

    /// <summary>The name and parent, or null when the text isn't a theme at all.</summary>
    public static Header? ReadHeader(string text, string fallbackName, out JsonObject? json, out string? problem)
    {
        json = null;
        problem = null;
        try
        {
            json = JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, AllowDuplicateProperties = false }) as JsonObject;
        }
        catch (JsonException error)
        {
            problem = $"isn't valid JSON (line {error.LineNumber + 1}): {error.Message}";
            return null;
        }

        if (json is null)
        {
            problem = "isn't a theme (it should be a { ... } object)";
            return null;
        }

        var name = Text(json["name"]) is { Length: > 0 } named ? named : fallbackName;
        return new Header(name.Trim(), Text(json["parent"])?.Trim());
    }

    /// <summary>
    /// <paramref name="parent"/> with every value <paramref name="json"/> sets.
    /// Problems are added as "line N: ...". Null when a size is zero or negative:
    /// the whole file is rejected and the current theme stays.
    /// </summary>
    public static Theme? Apply(Theme parent, JsonObject json, string text, List<string> problems)
    {
        if (!SizesArePositive(parent, json, text, problems, "")) return null;
        var theme = parent;
        // Names are read in any case, so "accent" is the accent too. Its tints follow unless set too;
        // two spellings of it are a mistake: the last one wins, as it does for the colour itself.
        var accents = json.Where(p => p.Key.Equals(nameof(Theme.Accent), StringComparison.OrdinalIgnoreCase)).ToList();
        if (accents.Count > 1)
            problems.Add($"line {Line(text, accents[^1].Key)}: \"{nameof(Theme.Accent)}\" is set more than once, so the last one is used");
        if (accents.Count > 0 && accents[^1].Value is { } accentJson && Colour(accentJson, out var accent))
            theme = ThemeLook.WithAccent(theme, accent);
        return Fill(theme, json, text, problems, "");
    }

    // Every numeric float token (a size, a radius, a font size, the animation speed) must be above zero.
    private static bool SizesArePositive(object target, JsonObject json, string text, List<string> problems, string path)
    {
        var valid = true;
        var properties = ThemeTokens.Of(target.GetType());
        foreach (var (key, value) in json)
        {
            if (path.Length == 0 && key is "name" or "parent" or "$schema") continue;
            var property = properties.FirstOrDefault(p => p.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (property is null) continue;
            if (property.PropertyType == typeof(float) && value is JsonValue number && number.TryGetValue<double>(out var size)
                && (!double.IsFinite(size) || size <= 0))
            {
                problems.Add($"line {Line(text, key)}: \"{path}{key}\" must be greater than zero, so the theme was skipped");
                valid = false;
            }
            else if (value is JsonObject inner && property.GetValue(target) is { } style)
            {
                valid &= SizesArePositive(style, inner, text, problems, path + property.Name + ".");
            }
        }

        return valid;
    }

    private static T Fill<T>(T target, JsonObject json, string text, List<string> problems, string path) where T : class
    {
        var properties = ThemeTokens.Of(target.GetType());
        foreach (var (key, value) in json)
        {
            if (path.Length == 0 && key is "name" or "parent" or "$schema") continue;
            var property = properties.FirstOrDefault(p => p.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (property is null)
            {
                problems.Add($"line {Line(text, key)}: \"{path}{key}\" isn't a theme value, so it was skipped");
                continue;
            }

            if (ValueOf(property, target, value, text, problems, path + property.Name + ".") is { } read)
                target = ThemeTokens.With(target, property, read);
            else
                problems.Add($"line {Line(text, key)}: \"{path}{key}\" has a value that doesn't fit, so the parent's is kept");
        }

        return target;
    }

    private static object? ValueOf(PropertyInfo property, object owner, JsonNode? json, string text, List<string> problems, string path)
    {
        if (json is null) return null;
        if (property.PropertyType == typeof(Vector4)) return Colour(json, out var colour) ? colour : null;
        if (property.PropertyType == typeof(float))
            return json is JsonValue number && number.TryGetValue<double>(out var value) && double.IsFinite(value) && Math.Abs(value) < 10_000
                ? (float)value : null;
        if (json is JsonObject inner && property.GetValue(owner) is { } style)
            return Fill(style, inner, text, problems, path);
        return null;
    }

    private static bool Colour(JsonNode json, out Vector4 colour)
    {
        colour = default;
        if (json is JsonValue value && value.TryGetValue<string>(out var text)) return ThemeTokens.TryHex(text, out colour);
        if (json is not JsonArray { Count: 3 or 4 } array) return false;
        var parts = new float[4] { 0, 0, 0, 1 };
        for (var i = 0; i < array.Count; i++)
        {
            if (array[i] is not JsonValue part || !part.TryGetValue<double>(out var channel) || channel is < 0 or > 1) return false;
            parts[i] = (float)channel;
        }

        colour = new Vector4(parts[0], parts[1], parts[2], parts[3]);
        return true;
    }

    /// <summary>Only what <paramref name="theme"/> changes from <paramref name="parent"/>, as an indented file.</summary>
    public static string Write(Theme theme, Theme parent, string name, string parentName)
    {
        var json = new JsonObject { ["name"] = name, ["parent"] = parentName };
        foreach (var (key, value) in Differences(theme, parent)) json[key] = value;
        return json.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    private static IEnumerable<(string, JsonNode)> Differences(object theme, object parent)
    {
        foreach (var property in ThemeTokens.Of(theme.GetType()))
        {
            var (mine, theirs) = (property.GetValue(theme), property.GetValue(parent));
            if (Equals(mine, theirs)) continue;
            if (mine is Vector4 colour) yield return (property.Name, JsonValue.Create(ThemeTokens.Hex(colour)));
            else if (mine is float number) yield return (property.Name, JsonValue.Create(MathF.Round(number, 3)));
            else if (mine is not null && theirs is not null)
            {
                var inner = new JsonObject();
                foreach (var (key, value) in Differences(mine, theirs)) inner[key] = value;
                if (inner.Count > 0) yield return (property.Name, inner);
            }
        }
    }

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static int Line(string text, string key)
    {
        var at = text.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
        return at < 0 ? 1 : text.AsSpan(0, at).Count('\n') + 1;
    }
}
