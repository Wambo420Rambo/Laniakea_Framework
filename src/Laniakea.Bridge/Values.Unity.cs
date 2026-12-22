using System;
using System.Globalization;

namespace Laniakea.Bridge
{
    // Unity's own ToString ("(1.0, 2.0, 3.0)", "RGBA(1.000, ...)") rounds and doesn't
    // read back. A single Unity vector or colour is written like a System.Numerics one,
    // so the menu reads it as Vector2, Vector3, Vector4 or a [Color] setting.
    internal static partial class Values
    {
        private static readonly string[] UnityAxes = ["x", "y", "z", "w"];
        private static readonly string[] UnityChannels = ["r", "g", "b", "a"];

        /// <summary>
        /// The components joined by commas, or null for any other type. Found by name: this
        /// package doesn't reference Unity. Color32's 0-255 channels become 0-1, like Color's.
        /// </summary>
        private static string? UnityText(object value)
        {
            var type = value.GetType();
            var (names, count) = type.FullName switch
            {
                "UnityEngine.Vector2" => (UnityAxes, 2),
                "UnityEngine.Vector3" => (UnityAxes, 3),
                "UnityEngine.Vector4" => (UnityAxes, 4),
                "UnityEngine.Color" or "UnityEngine.Color32" => (UnityChannels, 4),
                _ => (UnityAxes, 0),
            };
            if (count == 0) return null;

            var text = new string[count];
            for (var i = 0; i < count; i++)
            {
                float number;
                switch (type.GetField(names[i], Public)?.GetValue(value))
                {
                    case float axis: number = axis; break;
                    case byte channel: number = channel / 255f; break;
                    default: return null; // not the struct this name stands for
                }

                text[i] = number.ToString("R", CultureInfo.InvariantCulture);
            }

            return string.Join(",", text);
        }
    }
}
