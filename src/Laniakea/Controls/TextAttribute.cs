using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// A text box for a <c>string</c>: <c>[Text(Placeholder = "My menu")] public string Watermark = "";</c>
/// With <see cref="Lines"/> above 1 it is a box of several lines (notes, a message):
/// <c>[Text(Lines = 4, MaxLength = 500)] public string Notes = "";</c>
/// </summary>
public sealed class TextAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <summary>Grey hint shown while the box is empty.</summary>
    public string Placeholder { get; set; } = "";

    /// <summary>Longest text that can be typed, in characters.</summary>
    public int MaxLength { get; set; } = 32;

    /// <summary>How many lines tall the box is. 1 = a one-line box; more = Enter starts a new line.</summary>
    public int Lines { get; set; } = 1;

    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        if (MaxLength < 1)
            throw new NotSupportedException("needs a MaxLength of at least 1");
        if (Lines < 1)
            throw new NotSupportedException("needs at least 1 line");
        return Lines == 1 ? new TextControl(Placeholder, MaxLength) : new TextAreaControl(Placeholder, MaxLength, Lines);
    }
}

/// <summary>Draws <see cref="TextAttribute"/>: the field fills the control slot.</summary>
internal sealed class TextControl(string placeholder, int maxLength) : Control<string>
{
    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref string value)
    {
        var field = context.Bounds;
        value ??= "";
        context.TextField(field, ref value, placeholder, maxLength);
    }
}

/// <summary>Draws <see cref="TextAttribute"/> with several <see cref="TextAttribute.Lines"/>: a tall box under the label.</summary>
internal sealed class TextAreaControl(string placeholder, int maxLength, int lines) : Control<string>
{
    /// <inheritdoc/>
    public override float Height(Theme theme) => theme.RowHeight + 8f + lines * 18f;

    /// <inheritdoc/>
    public override bool Wide => true;

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref string value)
    {
        value ??= "";
        var b = context.Bounds;
        var theme = context.Theme;
        context.Painter.Text(TextStyle.Body, new Rect(b.X, b.Y, b.W, theme.RowHeight), context.Label, theme.Ink);
        var box = new Rect(b.X, b.Bottom - (lines * 18f + 12f), b.W, lines * 18f + 12f);
        context.TextArea(box, ref value, placeholder, maxLength);
    }
}
