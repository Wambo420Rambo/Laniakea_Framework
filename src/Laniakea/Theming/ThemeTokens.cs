using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Reflection;

namespace Laniakea.Theming;

/// <summary>
/// Every theme value by name, found by reflection once: colours, sizes, and
/// the style records inside (Toggle, Slider...). Used by theme files and the editor.
/// </summary>
internal static class ThemeTokens
{
    /// <summary>The settable values of <paramref name="type"/> (Theme or a style record). Read when files load, not per frame.</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = Kept)]
    public static PropertyInfo[] Of(Type type) => type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.CanRead && p.SetMethod is { IsPublic: true } && p.GetIndexParameters().Length == 0)
        .Where(p => p.PropertyType == typeof(Vector4) || p.PropertyType == typeof(float) || IsStyle(p.PropertyType))
        .ToArray();

    /// <summary>The colours of a theme, for the editor.</summary>
    public static PropertyInfo[] Colours { get; } = Of(typeof(Theme)).Where(p => p.PropertyType == typeof(Vector4)).ToArray();

    public static bool IsStyle(Type type) => type.IsClass && type.Namespace == "Laniakea" && type.Name.EndsWith("Style", StringComparison.Ordinal);

    // Only Theme and the style records come here, and those carry [DynamicallyAccessedMembers]:
    // their public properties and methods (the record's clone) stay in a trimmed or Native AOT app.
    private const string Kept = "Theme and the style records are annotated with DynamicallyAccessedMembers(PublicProperties | PublicMethods).";

    /// <summary>A copy of a record with one value changed (records' init setters work through reflection on a clone).</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = Kept)]
    public static T With<T>(T record, PropertyInfo property, object value) where T : class
    {
        var clone = (T)record.GetType().GetMethod("<Clone>$")!.Invoke(record, null)!;
        property.SetValue(clone, value);
        return clone;
    }

    /// <summary>"#RRGGBB" or "#RRGGBBAA".</summary>
    public static string Hex(Vector4 c)
    {
        static int B(float v) => (int)MathF.Round(Math.Clamp(v, 0f, 1f) * 255f);
        return c.W >= 0.999f ? $"#{B(c.X):X2}{B(c.Y):X2}{B(c.Z):X2}" : $"#{B(c.X):X2}{B(c.Y):X2}{B(c.Z):X2}{B(c.W):X2}";
    }

    /// <summary>Reads "#RGB", "#RRGGBB", "#RRGGBBAA" (the # is optional).</summary>
    public static bool TryHex(string text, out Vector4 colour)
    {
        colour = default;
        var hex = text.Trim().TrimStart('#');
        if (hex.Length == 3) hex = string.Concat(hex.Select(c => new string(c, 2)));
        if (hex.Length is not (6 or 8) || !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
            return false;
        if (hex.Length == 6) value = (value << 8) | 0xFF;
        colour = new Vector4((value >> 24 & 0xFF) / 255f, (value >> 16 & 0xFF) / 255f, (value >> 8 & 0xFF) / 255f, (value & 0xFF) / 255f);
        return true;
    }
}
