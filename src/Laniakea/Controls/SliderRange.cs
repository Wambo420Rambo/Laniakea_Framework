using System.Globalization;

namespace Laniakea;

/// <summary>What a <c>[Slider]</c> allows: range, step and how the value is shown.</summary>
public sealed record SliderRange(float Min, float Max, float Step, string? Format, string Suffix)
{
    /// <summary>The value moved onto the step grid and into the range.</summary>
    public float Snap(float value) => Snap((double)value);

    // The span of two finite floats can overflow float. Keep interpolation and the
    // step grid in double, and convert only after clamping to the original bounds.
    private float Snap(double value)
    {
        if (double.IsNaN(value)) value = Min;
        if (value <= Min) return Min;
        if (value >= Max) return Max;
        if (Step > 0f)
            value = Math.Round((value - Min) / Step, MidpointRounding.AwayFromZero) * Step + Min;
        return (float)Math.Clamp(value, Min, Max);
    }

    internal float Fraction(float value) => Max > Min
        ? (float)Math.Clamp(((double)value - Min) / ((double)Max - Min), 0d, 1d) : 0f;

    internal float At(float ratio) => Snap(Min + Math.Clamp((double)ratio, 0d, 1d) * ((double)Max - Min));

    internal float Move(float value, int direction) =>
        Snap((double)value + direction * (Step > 0 ? Step : ((double)Max - Min) / 100d));

    /// <summary>The bare number for typing, e.g. "42" or "0.65" (no suffix; a "%" format shows 0.65 as "65").</summary>
    public string Number(float value)
    {
        var format = Format ?? DefaultFormat();
        var percent = format.Contains('%');
        var digits = new string(format.Where(c => c is '0' or '#' or '.').ToArray());
        return (percent ? value * 100f : value).ToString(digits.Length > 0 ? digits : "0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>Reads a typed number (comma or point, an optional suffix or %). False if it isn't one.</summary>
    public bool TryParse(string text, out float value)
    {
        var format = Format ?? DefaultFormat();
        var cleaned = Clean(text, format);
        if (!float.TryParse(cleaned.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)) return false;
        if (format.Contains('%')) value /= 100f;
        return float.IsFinite(value);
    }

    /// <summary>Reads a typed whole number for an int slider, exactly (no float on the way). False if it isn't one.</summary>
    internal bool TryParseWhole(string text, out long value)
    {
        value = 0;
        var format = Format ?? "0";
        var cleaned = Clean(text, format).Replace(',', '.');
        if (!decimal.TryParse(cleaned, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)) return false;
        if (format.Contains('%')) number /= 100m;
        number = Math.Round(number, MidpointRounding.AwayFromZero);
        if (number is > long.MaxValue or < long.MinValue) return false;
        value = (long)number;
        return true;
    }

    /// <summary>The bare number for typing into an int slider.</summary>
    internal string NumberWhole(int value) =>
        (Format ?? "0").Contains('%') ? ((long)value * 100).ToString(CultureInfo.InvariantCulture) : value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Value text of an int slider, from the int itself.</summary>
    internal string TextWhole(int value) => value.ToString(Format ?? "0", Host.LaniakeaContext.Current.DisplayCulture) + Suffix;

    private string Clean(string text, string format)
    {
        var cleaned = text.Trim();
        var separator = Host.LaniakeaContext.Current.DisplayCulture.NumberFormat.NumberDecimalSeparator;
        if (separator != ".") cleaned = cleaned.Replace(separator, ".");
        var suffix = Suffix.Trim();
        if (suffix.Length != 0 && cleaned.EndsWith(suffix, StringComparison.Ordinal))
            cleaned = cleaned[..^suffix.Length].TrimEnd();
        if (format.Contains('%') && cleaned.EndsWith('%')) cleaned = cleaned[..^1].TrimEnd();
        if (format.EndsWith('°') && cleaned.EndsWith('°')) cleaned = cleaned[..^1].TrimEnd();
        return cleaned;
    }

    /// <summary>Value text, e.g. "42°", "0.65", "12 ms".</summary>
    public string Text(float value) => value.ToString(Format ?? DefaultFormat(), Host.LaniakeaContext.Current.DisplayCulture) + Suffix;

    // As many decimals as the step has: 0.01 -> "0.00", 0.5 -> "0.0", 1 -> "0".
    private string DefaultFormat()
    {
        if (Step <= 0f) return "0.00";
        var decimals = 0;
        for (var step = Step; decimals < 6 && MathF.Abs(step - MathF.Round(step)) > 1e-4f; step *= 10f)
            decimals++;
        return decimals == 0 ? "0" : "0." + new string('0', decimals);
    }
}
