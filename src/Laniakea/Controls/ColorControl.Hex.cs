using System.Numerics;
using Laniakea.Configs;
using Laniakea.Rendering;

namespace Laniakea;

// Hex text and HSV conversions.
internal sealed partial class ColorControl
{
    /// <summary>"#7C6BFF".</summary>
    public static string Hex(Vector4 colour)
    {
        static int Byte(float channel) => (int)MathF.Round(Math.Clamp(channel, 0f, 1f) * 255f);
        return $"#{Byte(colour.X):X2}{Byte(colour.Y):X2}{Byte(colour.Z):X2}";
    }

    /// <summary>"#7C6BFF80": the code with the opacity as a fourth byte.</summary>
    public static string HexWithAlpha(Vector4 colour) =>
        Hex(colour) + ((int)MathF.Round(Math.Clamp(colour.W, 0f, 1f) * 255f)).ToString("X2");

    // #RRGGBBAA: the only form that carries its own opacity.
    internal static bool HasAlpha(string? text) => (text ?? "").Trim().TrimStart('#').Length == 8;

    /// <summary>Reads "#RGB", "#RRGGBB" or "#RRGGBBAA" (the # is optional, spaces are ignored).</summary>
    public static bool TryParseHex(string? text, out Vector4 colour)
    {
        colour = default;
        var hex = (text ?? "").Trim().TrimStart('#');
        if (hex.Length == 3) hex = string.Concat(hex.Select(c => $"{c}{c}"));
        if (hex.Length is not (6 or 8) || !uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var bits))
            return false;
        if (hex.Length == 6) bits = (bits << 8) | 0xFF;
        colour = new Vector4(((bits >> 24) & 0xFF) / 255f, ((bits >> 16) & 0xFF) / 255f, ((bits >> 8) & 0xFF) / 255f, (bits & 0xFF) / 255f);
        return true;
    }

    internal static (float Hue, float Saturation, float Brightness) ToHsv(Vector4 colour)
    {
        var max = MathF.Max(colour.X, MathF.Max(colour.Y, colour.Z));
        var min = MathF.Min(colour.X, MathF.Min(colour.Y, colour.Z));
        var delta = max - min;
        var hue = 0f;
        if (delta > 0f)
        {
            if (max == colour.X) hue = (colour.Y - colour.Z) / delta % 6f;
            else if (max == colour.Y) hue = (colour.Z - colour.X) / delta + 2f;
            else hue = (colour.X - colour.Y) / delta + 4f;
            hue /= 6f;
            if (hue < 0f) hue += 1f;
        }
        return (hue, max > 0f ? delta / max : 0f, max);
    }

    internal static Vector4 FromHsv(float hue, float saturation, float brightness, float alpha)
    {
        var h = hue * 6f;
        var c = brightness * saturation;
        var x = c * (1f - MathF.Abs(h % 2f - 1f));
        var (r, g, b) = (int)h switch
        {
            0 => (c, x, 0f),
            1 => (x, c, 0f),
            2 => (0f, c, x),
            3 => (0f, x, c),
            4 => (x, 0f, c),
            _ => (c, 0f, x),
        };
        var m = brightness - c;
        return new Vector4(r + m, g + m, b + m, alpha);
    }
}
