using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Laniakea.Bridge
{
    internal static partial class Values
    {
        // Keep the token until its destination type is known; a double alone loses
        // integer bits above 2^53. The approximate value serves float/double and
        // preserves the shape of untyped object values.
        private readonly struct JsonNumber(string text, double approximate)
        {
            public readonly string Text = text;
            public readonly double Approximate = approximate;
        }

        private static partial class Json
        {
            public static bool TryRead(string text, out object? value)
            {
                value = null;
                var at = 0;
                try
                {
                    value = ReadValue(text, ref at, 0);
                    Skip(text, ref at);
                    return at == text.Length;
                }
                catch (Exception)
                {
                    return false;
                }
            }

            /// <summary>Deeper nesting than this is refused, so a hostile line can't overflow the stack.</summary>
            public const int MaxDepth = 64;

            private static object? ReadValue(string text, ref int at, int depth)
            {
                if (depth > MaxDepth) throw new FormatException();
                Skip(text, ref at);
                if (at >= text.Length) throw new FormatException();
                switch (text[at])
                {
                    case '{': return ReadObject(text, ref at, depth);
                    case '[': return ReadArray(text, ref at, depth);
                    case '"': return ReadString(text, ref at);
                    case 't': Expect(text, ref at, "true"); return true;
                    case 'f': Expect(text, ref at, "false"); return false;
                    case 'n': Expect(text, ref at, "null"); return null;
                    default: return ReadNumber(text, ref at);
                }
            }

            private static Dictionary<string, object?> ReadObject(string text, ref int at, int depth)
            {
                var map = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                at++; // {
                Skip(text, ref at);
                if (at < text.Length && text[at] == '}') { at++; return map; }
                while (true)
                {
                    Skip(text, ref at);
                    if (at >= text.Length || text[at] != '"') throw new FormatException();
                    var key = ReadString(text, ref at);
                    Skip(text, ref at);
                    if (at >= text.Length || text[at] != ':') throw new FormatException();
                    at++;
                    map[key] = ReadValue(text, ref at, depth + 1);
                    Skip(text, ref at);
                    if (at >= text.Length) throw new FormatException();
                    if (text[at] == ',') { at++; continue; }
                    if (text[at] == '}') { at++; return map; }
                    throw new FormatException();
                }
            }

            private static List<object?> ReadArray(string text, ref int at, int depth)
            {
                var list = new List<object?>();
                at++; // [
                Skip(text, ref at);
                if (at < text.Length && text[at] == ']') { at++; return list; }
                while (true)
                {
                    list.Add(ReadValue(text, ref at, depth + 1));
                    Skip(text, ref at);
                    if (at >= text.Length) throw new FormatException();
                    if (text[at] == ',') { at++; continue; }
                    if (text[at] == ']') { at++; return list; }
                    throw new FormatException();
                }
            }

            private static string ReadString(string text, ref int at)
            {
                at++; // "
                var value = new StringBuilder();
                while (at < text.Length)
                {
                    var c = text[at++];
                    if (c == '"') return value.ToString();
                    if (c != '\\')
                    {
                        value.Append(c);
                        continue;
                    }

                    if (at >= text.Length) throw new FormatException();
                    var escape = text[at++];
                    switch (escape)
                    {
                        case '"': value.Append('"'); break;
                        case '\\': value.Append('\\'); break;
                        case '/': value.Append('/'); break;
                        case 'b': value.Append('\b'); break;
                        case 'f': value.Append('\f'); break;
                        case 'n': value.Append('\n'); break;
                        case 'r': value.Append('\r'); break;
                        case 't': value.Append('\t'); break;
                        case 'u':
                            if (at + 4 > text.Length) throw new FormatException();
                            value.Append((char)int.Parse(text.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            at += 4;
                            break;
                        default: throw new FormatException();
                    }
                }

                throw new FormatException();
            }

            private static JsonNumber ReadNumber(string text, ref int at)
            {
                var start = at;
                while (at < text.Length && (char.IsDigit(text[at]) || text[at] is '-' or '+' or '.' or 'e' or 'E')) at++;
                if (at == start) throw new FormatException();
                var token = text.Substring(start, at - start);
                return new JsonNumber(token, double.Parse(token, NumberStyles.Float, CultureInfo.InvariantCulture));
            }

            private static void Expect(string text, ref int at, string word)
            {
                if (at + word.Length > text.Length || string.CompareOrdinal(text, at, word, 0, word.Length) != 0)
                    throw new FormatException();
                at += word.Length;
            }

            private static void Skip(string text, ref int at)
            {
                while (at < text.Length && char.IsWhiteSpace(text[at])) at++;
            }
        }
    }
}
