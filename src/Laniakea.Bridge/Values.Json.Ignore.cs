using System;
using System.Globalization;

namespace Laniakea.Bridge
{
    internal static partial class Values
    {
        private static partial class Json
        {
            // System.Text.Json's [JsonIgnore], found by name (no reference here). Its Condition
            // counts as it does there: Always (the default) skips the member, Never keeps it, and
            // WhenWritingNull / WhenWritingDefault skip only a null / default value.
            private enum Ignore { Never, Always, WhenWritingDefault, WhenWritingNull }

            private static Ignore Rule(object[] attributes)
            {
                foreach (var attribute in attributes)
                {
                    var type = attribute.GetType();
                    if (type.Name != "JsonIgnoreAttribute") continue;
                    var condition = type.GetProperty("Condition")?.GetValue(attribute, null);
                    // JsonIgnoreCondition: 0 Never, 1 Always, 2 WhenWritingDefault, 3 WhenWritingNull,
                    // 4 WhenWriting (skipped here, this writes), 5 WhenReading (kept).
                    return (condition is null ? 1 : Convert.ToInt32(condition, CultureInfo.InvariantCulture)) switch
                    {
                        0 or 5 => Ignore.Never,
                        2 => Ignore.WhenWritingDefault,
                        3 => Ignore.WhenWritingNull,
                        _ => Ignore.Always,
                    };
                }
                return Ignore.Never;
            }

            private static bool Skips(Ignore rule, object? member, Type type) => rule switch
            {
                Ignore.WhenWritingNull => member is null,
                Ignore.WhenWritingDefault => member is null || (type.IsValueType && Nullable.GetUnderlyingType(type) is null
                    && member.Equals(Activator.CreateInstance(type))),
                _ => false,
            };
        }
    }
}
