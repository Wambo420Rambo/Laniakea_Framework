using System.Globalization;

namespace Laniakea.Bridge
{
    internal static partial class Values
    {
        private static partial class Json
        {
            // A JSON string, escaped the way System.Text.Json reads it.
            private static void Quote(BoundedText text, string value)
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
