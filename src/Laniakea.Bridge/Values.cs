using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Laniakea.Bridge
{
    /// <summary>
    /// Setting values as text on the wire: invariant numbers, "true"/"false",
    /// enum names, vectors as "x,y,z,w", and lists as JSON (both directions).
    /// </summary>
    internal static partial class Values
    {
        public static string Format(object? value) => value switch
        {
            null => "",
            string text => text,
            bool flag => flag ? "true" : "false",
            Enum named => named.ToString(),
            DateTime date => date.ToString("O", Invariant),
            // "R": on .NET Framework and Mono a null format is "G", which drops digits.
            float number => number.ToString("R", Invariant),
            double number => number.ToString("R", Invariant),
            IEnumerable items => Json.Write(items),
            _ when Size(value.GetType()) > 0 => Join(value),
            _ when UnityText(value) is { } unity => unity,
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "",
        };

        // Only scalar and vector results are safe to share between reads.
        // An arbitrary struct can contain a mutable reference.
        internal static bool CanCache(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            return Type.GetTypeCode(type) != TypeCode.Object || Size(type) > 0;
        }

        public static bool TryParse<T>(string text, out T value)
        {
            value = default!;
            if (!TryParse(Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T), text, out var parsed)) return false;
            if (parsed is T typed) { value = typed; return true; }
            return parsed is null && default(T) is null;
        }

        // Scalars parse without exceptions: a setting that doesn't convert is an
        // ordinary answer here, read on the game's thread every frame.
        private static bool TryParse(Type type, string text, out object? value)
        {
            value = null;
            if (type == typeof(string)) { value = text; return true; }
            if (type.IsEnum) return TryEnum(type, text, out value);
            if (Size(type) > 0) return (value = Vector(text, type)) is not null;
            if (CollectionType(type) is not null) return TryCollection(type, text, out value);
            return TryScalar(Type.GetTypeCode(type), text, out value);
        }

        private const NumberStyles Integer = NumberStyles.Integer;
        private const NumberStyles Real = NumberStyles.Float | NumberStyles.AllowThousands;
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        private static bool TryScalar(TypeCode code, string text, out object? value)
        {
            value = null;
            switch (code)
            {
                case TypeCode.Boolean: { if (!bool.TryParse(text, out var v)) return false; value = v; return true; }
                case TypeCode.Char: { if (text.Length != 1) return false; value = text[0]; return true; }
                case TypeCode.SByte: { if (!sbyte.TryParse(text, Integer, Invariant, out var v)) return false; value = v; return true; }
                case TypeCode.Byte: { if (!byte.TryParse(text, Integer, Invariant, out var v)) return false; value = v; return true; }
                case TypeCode.Int16: { if (!short.TryParse(text, Integer, Invariant, out var v)) return false; value = v; return true; }
                case TypeCode.UInt16: { if (!ushort.TryParse(text, Integer, Invariant, out var v)) return false; value = v; return true; }
                case TypeCode.Int32: { if (!int.TryParse(text, Integer, Invariant, out var v)) return false; value = v; return true; }
                case TypeCode.UInt32: { if (!uint.TryParse(text, Integer, Invariant, out var v)) return false; value = v; return true; }
                case TypeCode.Int64: { if (!long.TryParse(text, Integer, Invariant, out var v)) return false; value = v; return true; }
                case TypeCode.UInt64: { if (!ulong.TryParse(text, Integer, Invariant, out var v)) return false; value = v; return true; }
                case TypeCode.Single: { if (!float.TryParse(text, Real, Invariant, out var v)) return false; value = v; return true; }
                case TypeCode.Double: { if (!double.TryParse(text, Real, Invariant, out var v)) return false; value = v; return true; }
                case TypeCode.Decimal: { if (!decimal.TryParse(text, NumberStyles.Number, Invariant, out var v)) return false; value = v; return true; }
                case TypeCode.DateTime: { if (!DateTime.TryParse(text, Invariant, DateTimeStyles.RoundtripKind, out var v)) return false; value = v; return true; }
                default: return false;
            }
        }

        // A member name (any case), one in-range integer, or named flags.
        private static bool TryEnum(Type type, string text, out object? value)
        {
            value = null;
            text = text.Trim();
            if (text.Length == 0) return false;
            var underlying = Enum.GetUnderlyingType(type);
            if (text[0] is >= '0' and <= '9' or '-' or '+')
            {
                if (!TryScalar(Type.GetTypeCode(underlying), text, out var number)) return false;
                value = Enum.ToObject(type, number!);
                return true;
            }
            var unsigned = underlying == typeof(ulong);
            var names = Enum.GetNames(type);
            var values = Enum.GetValues(type);
            ulong bits = 0;
            foreach (var raw in text.Split(','))
            {
                var part = raw.Trim();
                if (part.Length == 0) return false;
                var found = false;
                for (var i = 0; i < names.Length && !found; i++)
                {
                    if (!string.Equals(names[i], part, StringComparison.OrdinalIgnoreCase)) continue;
                    var rawValue = values.GetValue(i)!;
                    bits |= unsigned
                        ? Convert.ToUInt64(rawValue, Invariant)
                        : unchecked((ulong)Convert.ToInt64(rawValue, Invariant));
                    found = true;
                }

                if (!found) return false;
            }

            value = unsigned ? Enum.ToObject(type, bits) : Enum.ToObject(type, unchecked((long)bits));
            return true;
        }

        // Lists are JSON and built by reflection, so a type the builder can't make
        // (no parameterless constructor, say) ends here as "doesn't convert". Under IL2CPP
        // a generic list or dictionary type the game never used can be stripped, and
        // MakeGenericType or Activator then throw: the reason is kept for the warning.
        [ThreadStatic] private static string? _lastFailure;

        /// <summary>Why the last list conversion on this thread threw, or null; cleared by reading it.</summary>
        internal static string? TakeLastFailure()
        {
            var failure = _lastFailure;
            _lastFailure = null;
            return failure;
        }

        private static bool TryCollection(Type type, string text, out object? value)
        {
            value = null;
            _lastFailure = null;
            if (type == typeof(byte[]) && !text.TrimStart().StartsWith("[", StringComparison.Ordinal)) return TryBase64(type, text, out value);
            try
            {
                return Json.TryRead(text, out var node) && Build(type, node, out value);
            }
            catch (Exception error)
            {
                _lastFailure = error.GetType().Name + ": " + error.Message;
                return false;
            }
        }

        // System.Numerics vectors, found by name: this package targets netstandard2.0
        // without a reference to System.Numerics.Vectors, so the mod ships nothing extra.
        private static readonly string[] Axes = ["X", "Y", "Z", "W"];

        private static int Size(Type type) => type.FullName switch
        {
            "System.Numerics.Vector2" => 2,
            "System.Numerics.Vector3" => 3,
            "System.Numerics.Vector4" => 4,
            _ => 0,
        };

        private static string Join(object vector)
        {
            var type = vector.GetType();
            var text = new string[Size(type)];
            for (var i = 0; i < text.Length; i++)
                text[i] = ((float)type.GetField(Axes[i])!.GetValue(vector)!).ToString("R", CultureInfo.InvariantCulture);
            return string.Join(",", text);
        }

        private static object? Vector(string text, Type type)
        {
            var parts = text.Split(',');
            if (parts.Length != Size(type)) return null;
            var numbers = new object[parts.Length];
            for (var i = 0; i < parts.Length; i++)
            {
                if (!float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return null;
                numbers[i] = n;
            }
            return Activator.CreateInstance(type, numbers);
        }
    }
}
