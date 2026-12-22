using System.IO;
using System.Text;

namespace Laniakea.Bridge
{
    internal static partial class Values
    {
        private static partial class Json
        {
            // A depth or cycle check alone cannot bound the number of paths through
            // an interconnected graph. Stop before appending beyond the line limit,
            // even inside a single quoted string. Send checks the final escaped UTF-8
            // line (including its name and command) separately.
            private sealed class BoundedText
            {
                private readonly StringBuilder _text = new();

                private void Reserve(int length)
                {
                    if (length > LineFramer.MaxLineBytes - _text.Length)
                        throw new InvalidDataException($"JSON exceeds the bridge's {LineFramer.MaxLineBytes / 1024} KB line limit.");
                }

                public BoundedText Append(char value)
                {
                    Reserve(1);
                    _text.Append(value);
                    return this;
                }

                public BoundedText Append(string value)
                {
                    Reserve(value.Length);
                    _text.Append(value);
                    return this;
                }

                public override string ToString() => _text.ToString();
            }
        }
    }
}
