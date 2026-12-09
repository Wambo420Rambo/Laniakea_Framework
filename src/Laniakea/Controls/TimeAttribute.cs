using System.Globalization;
using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// A time box for a <c>TimeOnly</c> or <c>TimeSpan</c>: the user types "14:30"
/// (or "14:30:15" with <see cref="Seconds"/>).
/// <code>[Time] public TimeOnly Reminder = new(20, 0);</code>
/// </summary>
public sealed class TimeAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <summary>Shows and takes seconds too.</summary>
    public bool Seconds { get; set; }

    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(TimeOnly), typeof(TimeSpan));
        return valueType == typeof(TimeOnly) ? new TimeControl(Seconds) : new TimeSpanControl(Seconds);
    }
}

/// <summary>Draws <see cref="TimeAttribute"/> for a <c>TimeOnly</c>.</summary>
internal sealed class TimeControl(bool seconds = false) : Control<TimeOnly>
{
    private static readonly string[] Formats = ["H:mm", "HH:mm", "H:mm:ss", "HH:mm:ss", "Hmm", "HHmm"];
    private string _typed = "";
    private TimeOnly? _shown;

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref TimeOnly value)
    {
        if (_shown != value) (_typed, _shown) = (Show(value), value);
        if (context.TextField(context.Bounds, ref _typed, seconds ? "hh:mm:ss" : "hh:mm", 8, "time") && TryRead(_typed, out var typed))
            value = (TimeOnly)(_shown = typed);
    }

    /// <summary>Reads "14:30", "9:05" or "14:30:15"; false while it isn't a time yet.</summary>
    public static bool TryRead(string text, out TimeOnly value) =>
        TimeOnly.TryParseExact(text.Trim(), Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out value);

    private string Show(TimeOnly value) => value.ToString(seconds ? "HH:mm:ss" : "HH:mm", CultureInfo.InvariantCulture);
}

/// <summary>Draws <see cref="TimeAttribute"/> for a <c>TimeSpan</c> (a time of day, under 24 hours).</summary>
internal sealed class TimeSpanControl(bool seconds = false) : Control<TimeSpan>
{
    private readonly TimeControl _time = new(seconds);

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref TimeSpan value)
    {
        var time = TimeOnly.FromTimeSpan(Fit(value));
        var before = time;
        _time.Draw(context, ref time);
        // Only a real edit writes back; an out-of-range value is left for Sanitize,
        // so the first draw doesn't silently zero it and record a change.
        if (time != before)
            value = time.ToTimeSpan();
    }

    /// <inheritdoc/>
    public override void Sanitize(ref TimeSpan value) => value = Fit(value);

    private static TimeSpan Fit(TimeSpan value) => value < TimeSpan.Zero || value >= TimeSpan.FromDays(1) ? TimeSpan.Zero : value;
}
