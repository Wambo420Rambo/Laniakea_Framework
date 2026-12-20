using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Laniakea.Bridge
{
    internal static partial class Values
    {
        private static partial class Json
        {
            public static string Write(IEnumerable items)
            {
                var text = new StringBuilder();
                Write(text, items, depth: 0, new HashSet<object>(SameObject.Instance));
                return text.ToString();
            }

            // The objects being written right now: one met again is a cycle, written as null.
            private sealed class SameObject : IEqualityComparer<object>
            {
                public static readonly SameObject Instance = new();
                public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);
                public int GetHashCode(object value) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);
            }

            private static void Write(StringBuilder text, object? value, int depth, HashSet<object> open)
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

            private static void WriteValue(StringBuilder text, object? value, int depth, HashSet<object> open)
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
            private static void WriteMap(StringBuilder text, IDictionary map, int depth, HashSet<object> open)
            {
                text.Append('{');
                var first = true;
                foreach (DictionaryEntry entry in map)
                {
                    if (!first) text.Append(',');
                    first = false;
                    Quote(text, Format(entry.Key));
                    text.Append(':');
                    Write(text, entry.Value, depth + 1, open);
                }

                text.Append('}');
            }

            private static void WriteObject(StringBuilder text, object value, int depth, HashSet<object> open)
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
                    if (rule == Ignore.Always) continue;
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

            private static void Quote(StringBuilder text, string value)
            {
                text.Append('"');
                foreach (var c in value)
                {
                    switch (c)
                    {
                        case '"': text.Append("\\\""); break;
                        case '\\': text.Append("\\\\"); break;
                        case '\n': text.Append("\\n"); break;
                        case '\r': text.Append("\\r"); break;
                        case '\t': text.Append("\\t"); break;
                        default:
                            if (c < ' ') text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            else text.Append(c);
                            break;
                    }
                }

                text.Append('"');
            }
        }
    }
}
