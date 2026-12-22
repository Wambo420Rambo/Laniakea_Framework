using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace Laniakea.Bridge
{
    internal static partial class Values
    {
        private static partial class Json
        {
            public static string Write(IEnumerable items)
            {
                var text = new BoundedText();
                Write(text, items, depth: 0, new HashSet<object>(SameObject.Instance));
                return text.ToString();
            }

            // The objects being written right now: one met again is a cycle, written as null.
            // It also holds the struct types being written (WriteObject).
            private sealed class SameObject : IEqualityComparer<object>
            {
                public static readonly SameObject Instance = new();
                public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);
                public int GetHashCode(object value) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);
            }

            private static void Write(BoundedText text, object? value, int depth, HashSet<object> open)
            {
                // A list, map or object nested deeper than the reader accepts (MaxDepth on both
                // sides, System.Text.Json's default on the menu), or one that contains itself, is null.
                if (value is not (null or string) && !IsScalar(value) && (depth >= MaxDepth || (!value.GetType().IsValueType && !open.Add(value))))
                {
                    text.Append("null");
                    return;
                }

                try
                {
                    WriteValue(text, value, depth, open);
                }
                finally
                {
                    if (value is not null && !value.GetType().IsValueType) open.Remove(value);
                }
            }

            private static bool IsScalar(object value) =>
                value is bool or Enum or char or DateTime or float or double or sbyte or byte or short or ushort or int or uint or long or ulong or decimal;

            private static void WriteValue(BoundedText text, object? value, int depth, HashSet<object> open)
            {
                switch (value)
                {
                    case null: text.Append("null"); break;
                    case string s: Quote(text, s); break;
                    case bool b: text.Append(b ? "true" : "false"); break;
                    case Enum e: Quote(text, e.ToString()); break;
                    case char c: Quote(text, c.ToString()); break;
                    case DateTime date: Quote(text, date.ToString("O", CultureInfo.InvariantCulture)); break;
                    case float f:
                        if (float.IsNaN(f) || float.IsInfinity(f)) Quote(text, f.ToString("R", CultureInfo.InvariantCulture));
                        else text.Append(f.ToString("R", CultureInfo.InvariantCulture));
                        break;
                    case double d:
                        if (double.IsNaN(d) || double.IsInfinity(d)) Quote(text, d.ToString("R", CultureInfo.InvariantCulture));
                        else text.Append(d.ToString("R", CultureInfo.InvariantCulture));
                        break;
                    case sbyte or byte or short or ushort or int or uint or long or ulong or decimal:
                        text.Append(((IFormattable)value).ToString(null, CultureInfo.InvariantCulture));
                        break;
                    case IDictionary map:
                        WriteMap(text, map, depth, open);
                        break;
                    case IEnumerable items:
                        text.Append('[');
                        var first = true;
                        foreach (var item in items)
                        {
                            if (!first) text.Append(',');
                            first = false;
                            Write(text, item, depth + 1, open);
                        }

                        text.Append(']');
                        break;
                    default:
                        WriteObject(text, value!, depth, open);
                        break;
                }
            }

            // A dictionary as a JSON object, keys as text, the way System.Text.Json writes it.
            private static void WriteMap(BoundedText text, IDictionary map, int depth, HashSet<object> open)
            {
                text.Append('{');
                var first = true;
                foreach (DictionaryEntry entry in map)
                {
                    // JSON object keys must be scalar text. Formatting an enumerable key
                    // would start another writer, bypassing this traversal's limits.
                    if (entry.Key is IEnumerable and not string)
                        throw new System.IO.InvalidDataException("A collection cannot be used as a bridge JSON dictionary key.");
                    if (!first) text.Append(',');
                    first = false;
                    Quote(text, Format(entry.Key));
                    text.Append(':');
                    Write(text, entry.Value, depth + 1, open);
                }

                text.Append('}');
            }

            private static void WriteObject(BoundedText text, object value, int depth, HashSet<object> open)
            {
                // A struct's computed property can return a new struct of the same kind (Unity's
                // Color.linear, Vector3.normalized): each copy has it again, and with two such
                // properties every level doubles. Its type stays open while it is written, and a
                // property that would write an open struct type again is left out. Fields can't
                // nest a struct in itself, so they are written as before.
                var type = value.GetType();
                var marked = type.IsValueType && open.Add(type);
                try
                {
                    WriteMembers(text, value, depth, open);
                }
                finally
                {
                    if (marked) open.Remove(type);
                }
            }

            private static bool ReopensStruct(Type type, HashSet<object> open)
            {
                type = Nullable.GetUnderlyingType(type) ?? type;
                return type.IsValueType && open.Contains(type);
            }

            private static void WriteMembers(BoundedText text, object value, int depth, HashSet<object> open)
            {
                text.Append('{');
                var first = true;
                var written = new HashSet<string>(StringComparer.Ordinal); // one key once: a [JsonPropertyName] can repeat another member's name
                const BindingFlags Flags = BindingFlags.Public | BindingFlags.Instance;
                foreach (var field in value.GetType().GetFields(Flags))
                {
                    var rule = Rule(field.GetCustomAttributes(false));
                    if (field.IsStatic || rule == Ignore.Always) continue;
                    var member = field.GetValue(value);
                    if (Skips(rule, member, field.FieldType)) continue;
                    var name = JsonName(field);
                    if (!written.Add(name)) continue;
                    if (!first) text.Append(',');
                    first = false;
                    Quote(text, name);
                    text.Append(':');
                    Write(text, member, depth + 1, open);
                }

                foreach (var property in value.GetType().GetProperties(Flags))
                {
                    if (!property.CanRead || property.GetIndexParameters().Length > 0) continue;
                    var rule = Rule(property.GetCustomAttributes(false));
                    if (rule == Ignore.Always || ReopensStruct(property.PropertyType, open)) continue;
                    if (value.GetType().GetField(property.Name, Flags) is not null) continue; // a field already wrote it
                    var member = property.GetValue(value, null);
                    if (Skips(rule, member, property.PropertyType)) continue;
                    var name = JsonName(property);
                    if (!written.Add(name)) continue;
                    if (!first) text.Append(',');
                    first = false;
                    Quote(text, name);
                    text.Append(':');
                    Write(text, member, depth + 1, open);
                }

                text.Append('}');
            }

        }
    }
}
