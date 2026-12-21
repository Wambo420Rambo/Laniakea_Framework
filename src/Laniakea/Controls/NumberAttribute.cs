using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// A number box for an <c>int</c>, <c>float</c> or <c>double</c>: type the
/// value, or step it with − and +. Typed values outside
/// <see cref="Min"/>…<see cref="Max"/> are pulled back in.
/// <code>[Number(0, 10000, Step = 50, Suffix = " ms")] public int Delay = 250;</code>
/// </summary>
public sealed class NumberAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <summary>A box between <paramref name="min"/> and <paramref name="max"/>.</summary>
    public NumberAttribute(double min, double max, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : this(line, file) => (Min, Max) = (min, max);

    /// <summary>The smallest value (default: no limit).</summary>
    public double Min { get; } = double.MinValue;
    /// <summary>The largest value (default: no limit).</summary>
    public double Max { get; } = double.MaxValue;

    /// <summary>What − and + add or take away. Default 1.</summary>
    public double Step { get; set; } = 1;

    /// <summary>.NET number format for the shown value, e.g. <c>"0.00"</c>. Default: as typed.</summary>
    public string? Format { get; set; }

    /// <summary>Text after the value, e.g. <c>" ms"</c> (shown, not typed).</summary>
    public string? Suffix { get; set; }

    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(int), typeof(float), typeof(double));
        if (!(Max > Min)) throw new NotSupportedException($"Max ({Max}) must be greater than Min ({Min})");
        if (!(Step > 0) || !double.IsFinite(Step)) throw new NotSupportedException($"Step must be a finite number above 0 ({Step})");
        if (valueType == typeof(int) && Math.Ceiling(Min) > Math.Floor(Max))
            throw new NotSupportedException($"has no whole number between Min ({Min}) and Max ({Max})");
        var range = new NumberRange(Min, Max, Step, Format, Suffix ?? "");
        if (valueType == typeof(int)) return new NumberControl<int>(range);
        return valueType == typeof(float) ? new NumberControl<float>(range) : new NumberControl<double>(range);
    }
}

/// <summary>The limits and look of a number box.</summary>
internal sealed record NumberRange(double Min, double Max, double Step, string? Format = null, string Suffix = "");

/// <summary>Draws <see cref="NumberAttribute"/>: -, the typed value, +.</summary>
internal sealed class NumberControl<T>(NumberRange range) : Control<T> where T : struct, INumber<T>
{
    private string _typed = "";
    private T? _shown;
    private int _language;
    private bool _typedIsStale; // the box shows text that isn't the value (out of range, not a number yet)

    /// <summary>The limits it was made with.</summary>
    public NumberRange Range => range;

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref T value)
    {
        var b = context.Bounds;
        var side = b.H;
        var minus = new Rect(b.X, b.Y, side, b.H);
        var plus = new Rect(b.Right - side, b.Y, side, b.H);
        var box = new Rect(minus.Right + 4f, b.Y, b.W - side * 2f - 8f, b.H);

        if (Step(context, minus, "-", "minus")) value = Clamp(double.CreateChecked(value) - range.Step);
        if (Step(context, plus, "+", "plus")) value = Clamp(double.CreateChecked(value) + range.Step);

        if (!_shown.HasValue || _shown.Value != value || _language != context.App.LanguageVersion)
            (_typed, _shown, _language) = (Show(value), value, context.App.LanguageVersion);
        if (context.TextField(box, ref _typed, "0", 24, "box"))
        {
            if (TryRead(_typed, out var typed))
            {
                value = Clamp(typed);
                _shown = value;
                _typedIsStale = double.CreateChecked(value) != typed;
            }
            else
            {
                _typedIsStale = true;
            }
        }

        // Once the box lets go of the keyboard, it shows the value really kept (999 typed in 0-100 shows 100).
        if (_typedIsStale && !context.TextFieldActive("box")) (_typed, _shown, _typedIsStale) = (Show(value), value, false);
        if (range.Suffix.Length > 0)
            context.Painter.Text(TextStyle.Caption, box with { W = box.W - context.Theme.ItemInset }, range.Suffix.Trim(), context.Theme.Ink3, Align.Right);
    }

    /// <inheritdoc/>
    public override void Sanitize(ref T value) => value = Clamp(double.CreateChecked(value));

    /// <summary>Reads typed text (either culture's decimal point); false while it isn't a number yet.</summary>
    /// <remarks>NaN and infinity (also an overflowing "1e400") are not numbers a user means: false.</remarks>
    public static bool TryRead(string text, out double value) =>
        (double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
         || double.TryParse(text.Trim(), NumberStyles.Float, Host.LaniakeaContext.Current.DisplayCulture, out value)
         || double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out value))
        && double.IsFinite(value);

    private T Clamp(double value)
    {
        if (double.IsNaN(value)) value = range.Min > double.MinValue ? range.Min : 0;
        var (min, max) = (range.Min, range.Max);
        if (typeof(T) == typeof(int))
        {
            // Round first, then keep to the whole numbers inside the range: [0.2, 1.8] allows only 1.
            (min, max) = (Math.Ceiling(min), Math.Floor(max));
            value = Math.Round(value, MidpointRounding.AwayFromZero);
        }
        value = Math.Clamp(value, min, Math.Max(min, max));
        return T.CreateSaturating(value);
    }

    private string Show(T value) => range.Format is { } format
        ? double.CreateChecked(value).ToString(format, Host.LaniakeaContext.Current.DisplayCulture)
        : Convert.ToString(value, Host.LaniakeaContext.Current.DisplayCulture) ?? "0";

    private static bool Step(ControlContext context, Rect area, string sign, string part)
    {
        var t = context.Theme;
        var clicked = context.Clicked(area, out var hovered, part);
        context.Painter.Fill(area, hovered ? t.HoverStrong : t.Hover, t.FrameRadius);
        context.Painter.Border(area, hovered ? t.AccentLine : t.Line, t.FrameRadius);
        context.Painter.Text(TextStyle.Body, area, sign, hovered ? t.Ink : t.Ink2, Align.Center);
        return clicked;
    }
}
