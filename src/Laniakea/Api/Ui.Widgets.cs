using System.Numerics;
using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea;

// The widgets: each draws the control the matching attribute uses.
public sealed partial class Ui
{
    /// <summary>A switch. True on the frame it is flipped.</summary>
    public bool Toggle(string label, ref bool value, string? id = null) => Draw<bool, ToggleControl>(label, id, "toggle", ref value, static () => new ToggleControl());

    /// <summary>A switch that saves itself.</summary>
    public bool Toggle(string label, Saved<bool> value, string? id = null)
    {
        var v = value.Value;
        if (!Toggle(label, ref v, id)) return false;
        value.Value = v;
        return true;
    }

    /// <summary>A slider from <paramref name="min"/> to <paramref name="max"/>. True while it moves.</summary>
    public bool Slider(string label, ref float value, float min, float max, float step = 0f, string? format = null, string suffix = "", string? id = null)
    {
        var widget = Get(id ?? label, "slider");
        if (!(max > min)) max = min; // an empty or inverted range from code: the value sits on min
        if (Reshape(widget, (min, max, step, format, suffix)) || widget.Control is not FloatSliderControl)
            widget.Control = new FloatSliderControl(new SliderRange(min, max, step, format, suffix));
        var control = (FloatSliderControl)widget.Control!;
        return Draw(label, widget, control, ref value);
    }

    /// <summary>A slider that saves itself. A saved value outside the range is pulled in and saved that way too.</summary>
    public bool Slider(string label, Saved<float> value, float min, float max, float step = 0f, string? format = null, string suffix = "", string? id = null)
    {
        var v = value.Value;
        var moved = Slider(label, ref v, min, max, step, format, suffix, id);
        if (!moved && v.Equals(value.Value)) return false;
        value.Value = v; // moved, or corrected into the range before drawing
        return true;
    }

    /// <summary>A slider for whole numbers.</summary>
    public bool Slider(string label, ref int value, int min, int max, string suffix = "", string? id = null)
    {
        var widget = Get(id ?? label, "islider");
        if (max < min) max = min;
        if (Reshape(widget, (min, max, 1, null, suffix)) || widget.Control is not IntSliderControl)
            widget.Control = new IntSliderControl(new SliderRange(min, max, 1f, null, suffix), min, max);
        var control = (IntSliderControl)widget.Control!;
        return Draw(label, widget, control, ref value);
    }

    /// <summary>A dropdown of <paramref name="options"/>; <paramref name="selected"/> is the chosen index.</summary>
    public bool Dropdown(string label, ref int selected, IReadOnlyList<string> options, string? id = null)
    {
        var widget = Get(id ?? label, "dropdown");
        var slot = Row(label);
        var before = selected;
        DropdownView.Draw(Context(slot, widget, label), options, ref selected);
        return Report(before != selected);
    }

    /// <summary>A dropdown of an enum's values (shown as words: <c>LowestHealth</c> is "Lowest health").</summary>
    public bool Dropdown<TEnum>(string label, ref TEnum value, string? id = null) where TEnum : struct, Enum
    {
        var widget = Get(id ?? label, "enum");
        if (widget.Control is not Control<TEnum> control)
            widget.Control = control = MakeEnumDropdown<TEnum>();
        return Draw(label, widget, control, ref value);
    }

    // A [Flags] enum gets the multi-select list, as [Dropdown] does; a plain one picks a single value.
    private static Control<TEnum> MakeEnumDropdown<TEnum>() where TEnum : struct, Enum
    {
        if (typeof(TEnum).IsDefined(typeof(FlagsAttribute), false) && DropdownAttribute.FlagValues(typeof(TEnum)) is { Count: > 0 } flags)
            return new FlagsDropdownControl<TEnum>(flags.Select(flag => Model.Labels.FromName(Enum.GetName(typeof(TEnum), flag)!)).ToList());
        return new EnumDropdownControl<TEnum>(Enum.GetNames<TEnum>().Select(Model.Labels.FromName).ToList());
    }

    /// <summary>A colour swatch that opens a picker.</summary>
    public bool Color(string label, ref Vector4 value, string? id = null) => Draw<Vector4, ColorControl>(label, id, "color", ref value, static () => new ColorControl());

    /// <summary>A key or mouse button chip: click, then press a key.</summary>
    public bool Keybind(string label, ref Key value, string? id = null) => Draw<Key, KeybindControl>(label, id, "key", ref value, static () => new KeybindControl());

    /// <summary>A one-line text box.</summary>
    public bool TextBox(string label, ref string value, string placeholder = "", int maxLength = 64, string? id = null)
    {
        var widget = Get(id ?? label, "text");
        if (Reshape(widget, (maxLength, 0, 0, null, placeholder)) || widget.Control is not TextControl)
            widget.Control = new TextControl(placeholder, maxLength);
        var control = (TextControl)widget.Control!;
        return Draw(label, widget, control, ref value);
    }

    /// <summary>A button as wide as its text (put several on a line with <see cref="Same"/>). True on the frame it is clicked.</summary>
    [OverloadResolutionPriority(1)] // Button("Text", null) stays the id overload
    public bool Button(string text, string? id = null) => Button(text, ButtonStyle.Plain, id);

    /// <summary>
    /// A button in <paramref name="style"/> (<see cref="ButtonStyle.Danger"/> for a delete, say).
    /// </summary>
    public bool Button(string text, ButtonStyle style, string? id = null)
    {
        var widget = Get(id ?? text, "button");
        var line = Next(Theme.ButtonHeight);
        var area = line with { W = MathF.Min(line.W, MathF.Max(80f, Painter.Measure(TextStyle.Body, text).X + 32f)) };
        _last = area;
        return ButtonView.Draw(Context(area, widget, text), area, text, "", style);
    }

    /// <summary>
    /// A button that runs <paramref name="onClick"/> when clicked, for a code page
    /// (attributes use a <c>[Button]</c> method). True on the frame it is clicked.
    /// </summary>
    public bool Button(string text, Action onClick, string? id = null)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        if (!Button(text, ButtonStyle.Plain, id)) return false;
        try
        {
            onClick();
        }
        catch (Exception error)
        {
            Host.Faults.Report(text, error);
        }
        finally
        {
            MarkChanged(); // the callback may have changed settings outside a widget
        }

        return true;
    }

    /// <summary>A line of text.</summary>
    public void Text(string text, TextStyle style = TextStyle.Body, Vector4? colour = null)
    {
        var line = Next(Painter.Measure(style, text).Y + 4f);
        Painter.Text(style, line, text, colour ?? Theme.Ink2);
    }

    /// <summary>
    /// A picture <paramref name="height"/> tall (PNG, JPG, BMP or an animated GIF),
    /// cropped to the width. Nothing is drawn while it can't be read.
    /// </summary>
    public void Picture(string path, float height, float radius = 6f)
    {
        var area = Next(height);
        if (Pictures.TryGet(path, out var texture, out var size)) Painter.Image(area, texture, size, radius);
    }

    private bool Draw<T, TControl>(string label, string? id, string kind, ref T value, Func<TControl> make) where TControl : Control<T>
    {
        var widget = Get(id ?? label, kind);
        var control = widget.Control as TControl ?? (TControl)(widget.Control = make());
        return Draw(label, widget, control, ref value);
    }

    private bool Draw<T>(string label, Widget widget, Control<T> control, ref T value)
    {
        // Clamp a value handed in out of range (a Saved<T> loaded below a slider's minimum), so it renders right, not wrong until touched.
        control.Sanitize(ref value);
        var slot = Row(label, control.LayoutHeight(Theme, label));
        var before = value;
        control.Draw(Context(slot, widget, label), ref value);
        return Report(!EqualityComparer<T>.Default.Equals(before, value));
    }
}
