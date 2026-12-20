using Laniakea.Rendering;

namespace Laniakea;

// Number boxes, text of several lines, dates and times.
public sealed partial class Ui
{
    /// <summary>A number box: type it, or step it with − and +. True on the frames it changes.</summary>
    public bool Number(string label, ref float value, float min = float.MinValue, float max = float.MaxValue, float step = 1f, string? format = null, string suffix = "", string? id = null)
    {
        var widget = Get(id ?? label, "number");
        if (!(max >= min)) max = min; // an inverted range from code: the value sits on min
        if (Reshape(widget, (min, max, step, format, suffix)) || widget.Control is not NumberControl<float>)
            widget.Control = new NumberControl<float>(new NumberRange(min, max, step, format, suffix));
        var control = (NumberControl<float>)widget.Control!;
        return Draw(label, widget, control, ref value);
    }

    /// <summary>A number box for whole numbers.</summary>
    public bool Number(string label, ref int value, int min = int.MinValue, int max = int.MaxValue, int step = 1, string suffix = "", string? id = null)
    {
        var widget = Get(id ?? label, "inumber");
        if (max < min) max = min;
        if (Reshape(widget, (min, max, step, null, suffix)) || widget.Control is not NumberControl<int>)
            widget.Control = new NumberControl<int>(new NumberRange(min, max, step, null, suffix));
        var control = (NumberControl<int>)widget.Control!;
        return Draw(label, widget, control, ref value);
    }

    /// <summary>A text box of <paramref name="lines"/> lines under its label; Enter starts a new line.</summary>
    public bool TextArea(string label, ref string value, int lines = 4, string placeholder = "", int maxLength = 1000, string? id = null)
    {
        var widget = Get(id ?? label, "area");
        if (label.Length > 0) Text(label, TextStyle.Body, Theme.Ink);
        var box = Next(lines * 18f + 12f);
        return Report(Context(box, widget, label).TextArea(box, ref value, placeholder, maxLength));
    }

    /// <summary>A date field that opens a calendar.</summary>
    public bool Date(string label, ref DateOnly value, string? id = null) => Draw<DateOnly, DateControl>(label, id, "date", ref value, static () => new DateControl());

    /// <summary>A time box: type "14:30".</summary>
    public bool Time(string label, ref TimeOnly value, string? id = null) => Draw<TimeOnly, TimeControl>(label, id, "time", ref value, static () => new TimeControl());
}
