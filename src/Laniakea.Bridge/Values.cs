using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
            IEnumerable items => Json.Write(items),
            _ when Size(value.GetType()) > 0 => Join(value),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "",
        };

        /// <summary>The non-generic form of <see cref="TryParse{T}"/>, for a member's type known only at run time.</summary>
        public static bool TryParse(Type type, string text, out object? value)
        {
            var arguments = new object?[] { text, null };
            var ok = (bool)ParseMethod.MakeGenericMethod(type).Invoke(null, arguments)!;
            value = arguments[1];
            return ok;
        }

        private static readonly System.Reflection.MethodInfo ParseMethod = typeof(Values).GetMethods()
            .First(m => m.Name == nameof(TryParse) && m.IsGenericMethodDefinition);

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
                else if (CollectionType(type) is not null)
                {
                    if (!Json.TryRead(text, out var node) || !Build(type, node, out parsed)) return false;
                }
                else if (Size(type) > 0)
                {
                    if (Vector(text, type) is not { } vector) return false;
                    parsed = vector;
                }
                else if (typeof(IConvertible).IsAssignableFrom(type)) parsed = Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
                else return false;
                value = (T)parsed!;
                return true;
            }
            catch (Exception)
            {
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

        // The element type of an array, List<T> or IList<T>; null for anything else.
    }
}
