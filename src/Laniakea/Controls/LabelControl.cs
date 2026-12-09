using System.Globalization;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>Draws <see cref="LabelAttribute"/>: the member's value as right-aligned text.</summary>
internal sealed class LabelControl(string? format, bool accent) : UnboundControl
{
    private Func<MemberBinding, string>? _text;

    internal override void Draw(ControlContext context, MemberBinding? member)
    {
        var text = member is null ? "—" : (_text ??= Reader(member.Type))(member);
        var theme = context.Theme;
        context.Painter.Text(TextStyle.Body, context.Bounds, text, accent ? theme.Accent2 : theme.Ink2, Align.Right);
    }

    // Reads the member typed (no boxing) and makes its text only when the value changes.
    private Func<MemberBinding, string> Reader(Type type) => TypeOps.For(type).Label(format);

    /// <summary>The text for one value.</summary>
    internal static string Text<T>(T value, string? format) => value switch
    {
        null => "—",
        IFormattable formattable when format is not null => formattable.ToString(format, CultureInfo.InvariantCulture),
        bool flag => flag ? "Yes" : "No",
        _ => value.ToString() ?? "",
    };
}
