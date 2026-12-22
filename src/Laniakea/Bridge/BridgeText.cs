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
        DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
        Vector2 v => Join(v.X, v.Y),
        Vector3 v => Join(v.X, v.Y, v.Z),
        Vector4 v => Join(v.X, v.Y, v.Z, v.W),
        IEnumerable => BoundedJson.Write(value, ValueJson.Bridge.GetTypeInfo(value.GetType()), LineFramer.MaxLineBytes),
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
            else if (type == typeof(bool)) parsed = bool.TryParse(text, out var flag) ? flag : null;
            else if (type.IsEnum) parsed = Enum.TryParse(type, text, ignoreCase: true, out var named) ? named : null;
            else if (type == typeof(Vector2)) parsed = Split(text, 2) is { } a ? new Vector2(a[0], a[1]) : null;
            else if (type == typeof(Vector3)) parsed = Split(text, 3) is { } a ? new Vector3(a[0], a[1], a[2]) : null;
            else if (type == typeof(Vector4)) parsed = Split(text, 4) is { } a ? new Vector4(a[0], a[1], a[2], a[3]) : null;
            else if (type == typeof(Bind)) parsed = ReadBind(text);
            else if (TypeOps.For(typeof(T)).IsCollection || typeof(IEnumerable).IsAssignableFrom(type))
            {
                value = JsonSerializer.Deserialize(text, ValueJson.Info<T>(ValueJson.Bridge))!;
                return value is not null;
            }
            else parsed = Scalar(Type.GetTypeCode(type), text);
            if (parsed is null) return false;
            value = (T)parsed;
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return false;
        }
    }

    // Numbers and the other IConvertible scalars, without the exceptions of Convert.ChangeType:
    // a game asking for a value that doesn't fit is an ordinary answer, not an error.
    private static object? Scalar(TypeCode code, string text)
    {
        const NumberStyles Integer = NumberStyles.Integer, Real = NumberStyles.Float | NumberStyles.AllowThousands;
        var c = CultureInfo.InvariantCulture;
        return code switch
        {
            TypeCode.Char => text.Length == 1 ? text[0] : null,
            TypeCode.SByte => sbyte.TryParse(text, Integer, c, out var v) ? v : null,
            TypeCode.Byte => byte.TryParse(text, Integer, c, out var v) ? v : null,
            TypeCode.Int16 => short.TryParse(text, Integer, c, out var v) ? v : null,
            TypeCode.UInt16 => ushort.TryParse(text, Integer, c, out var v) ? v : null,
            TypeCode.Int32 => int.TryParse(text, Integer, c, out var v) ? v : null,
            TypeCode.UInt32 => uint.TryParse(text, Integer, c, out var v) ? v : null,
            TypeCode.Int64 => long.TryParse(text, Integer, c, out var v) ? v : null,
            TypeCode.UInt64 => ulong.TryParse(text, Integer, c, out var v) ? v : null,
            TypeCode.Single => float.TryParse(text, Real, c, out var v) ? v : null,
            TypeCode.Double => double.TryParse(text, Real, c, out var v) ? v : null,
            TypeCode.Decimal => decimal.TryParse(text, NumberStyles.Number, c, out var v) ? v : null,
            TypeCode.DateTime => DateTime.TryParse(text, c, DateTimeStyles.RoundtripKind, out var v) ? v : null,
            _ => null,
        };
    }

    // "Key:Mode" as LaniakeaBridge.Text writes it and the game's LinkBind reads it; a key alone is Hold.
    private static Bind? ReadBind(string text)
    {
        var colon = text.LastIndexOf(':');
        var key = colon < 0 ? text : text[..colon];
        var mode = BindMode.Hold;
        if (key.Length == 0 || !Enum.TryParse(key.Trim(), ignoreCase: true, out Key parsedKey) || !Enum.IsDefined(parsedKey)
            || char.IsDigit(key.Trim()[0]))
            return null;
        if (colon >= 0 && (!Enum.TryParse(text[(colon + 1)..].Trim(), ignoreCase: true, out mode) || !Enum.IsDefined(mode)
            || char.IsDigit(text[(colon + 1)..].Trim().FirstOrDefault())))
            return null;
        return new Bind(parsedKey, mode);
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
