using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Bridge;

/// <summary>
/// The menu's side of the bridge's value text, the same format the game side
/// (Laniakea.Bridge's Values) reads and writes: invariant numbers, "true"/"false",
/// enum names, vectors as "x,y,z,w" and lists as JSON. Made without
/// reflection: typed code for each member type, JSON from <see cref="ValueJson"/>.
/// </summary>
internal static class BridgeText
{
    public static string Format(object? value) => value switch
    {
        null => "",
        string text => text,
        bool flag => flag ? "true" : "false",
        Enum named => named.ToString(),
        Vector2 v => Join(v.X, v.Y),
        Vector3 v => Join(v.X, v.Y, v.Z),
        Vector4 v => Join(v.X, v.Y, v.Z, v.W),
        IEnumerable => JsonSerializer.Serialize(value, ValueJson.Bridge.GetTypeInfo(value.GetType())),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };

    /// <summary>For a member's type known only at run time.</summary>
    public static bool TryParse(Type type, string text, out object? value) => TypeOps.For(type).TryParse(text, out value);

    public static bool TryParse<T>(string text, out T value)
    {
        value = default!;
        var type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        try
        {
            object? parsed;
            if (type == typeof(string)) parsed = text;
            else if (type == typeof(bool)) parsed = bool.Parse(text);
            else if (type.IsEnum) parsed = Enum.Parse(type, text, ignoreCase: true);
            else if (type == typeof(Vector2)) parsed = Split(text, 2) is { } a ? new Vector2(a[0], a[1]) : null;
            else if (type == typeof(Vector3)) parsed = Split(text, 3) is { } a ? new Vector3(a[0], a[1], a[2]) : null;
            else if (type == typeof(Vector4)) parsed = Split(text, 4) is { } a ? new Vector4(a[0], a[1], a[2], a[3]) : null;
            else if (TypeOps.For(typeof(T)).IsCollection || typeof(IEnumerable).IsAssignableFrom(type))
            {
                value = JsonSerializer.Deserialize(text, ValueJson.Info<T>(ValueJson.Bridge))!;
                return value is not null;
            }
            else if (typeof(IConvertible).IsAssignableFrom(type)) parsed = Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
            else return false;
            if (parsed is null) return false;
            value = (T)parsed;
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return false;
        }
    }

    private static string Join(params float[] axes) =>
        string.Join(",", axes.Select(axis => axis.ToString("R", CultureInfo.InvariantCulture)));

    private static float[]? Split(string text, int size)
    {
        var parts = text.Split(',');
        if (parts.Length != size) return null;
        var numbers = new float[size];
        for (var i = 0; i < size; i++)
            if (!float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i])) return null;
        return numbers;
    }
}
