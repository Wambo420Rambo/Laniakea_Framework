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
                Write(text, items, depth: 0);
                return text.ToString();
            }

            private static void Write(StringBuilder text, object? value, int depth)
            {
                if (depth > 8) { text.Append("null"); return; }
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
                    case IEnumerable items:
                        text.Append('[');
                        var first = true;
                        foreach (var item in items)
                        {
                            if (!first) text.Append(',');
                            first = false;
                            Write(text, item, depth + 1);
                        }

                        text.Append(']');
                        break;
                    default:
                        WriteObject(text, value, depth);
                        break;
                }
            }

            private static void WriteObject(StringBuilder text, object value, int depth)
            {
                text.Append('{');
                var first = true;
                const BindingFlags Flags = BindingFlags.Public | BindingFlags.Instance;
                foreach (var field in value.GetType().GetFields(Flags))
                {
                    if (field.IsStatic || Ignored(field.GetCustomAttributes(false))) continue;
                    if (!first) text.Append(',');
                    first = false;
                    Quote(text, field.Name);
                    text.Append(':');
                    Write(text, field.GetValue(value), depth + 1);
                }

                foreach (var property in value.GetType().GetProperties(Flags))
                {
                    if (!property.CanRead || property.GetIndexParameters().Length > 0 || Ignored(property.GetCustomAttributes(false))) continue;
                    if (value.GetType().GetField(property.Name, Flags) is not null) continue; // a field already wrote it
                    if (!first) text.Append(',');
                    first = false;
                    Quote(text, property.Name);
                    text.Append(':');
                    Write(text, property.GetValue(value, null), depth + 1);
                }

                text.Append('}');
            }

            private static bool Ignored(object[] attributes)
            {
                foreach (var attribute in attributes)
                    if (attribute.GetType().Name == "JsonIgnoreAttribute") return true;
                return false;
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
