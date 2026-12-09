using System.Numerics;
using ImGuiNET;

namespace Laniakea.Rendering;

/// <summary>Text for your own drawing (<see cref="LaniakeaOptions.OnDraw"/>): at a point, any size, outlined so it reads over any picture.</summary>
public readonly partial struct Painter
{
    private static readonly Vector2[] OutlineOffsets =
    [
        new(-1, -1), new(0, -1), new(1, -1),
        new(-1, 0), new(1, 0),
        new(-1, 1), new(0, 1), new(1, 1),
    ];

    /// <summary>
    /// Draws <paramref name="text"/> with its top edge at <paramref name="position"/>.
    /// <paramref name="align"/> says which part of the text sits on the point
    /// (<c>Align.Center</c> to centre a name over a box). <paramref name="size"/>
    /// is in pixels (0 = the theme's body size). With <paramref name="outline"/>,
    /// a thin black edge keeps it readable over bright scenes.
    /// <code>painter.TextAt(new(box.Center.X, box.Y - 16), "Target", colour, align: Align.Center);</code>
    /// </summary>
    public void TextAt(Vector2 position, string text, Vector4 colour, float size = 0f, Align align = Align.Left, bool outline = true)
    {
        if (string.IsNullOrEmpty(text)) return;
        var pixels = size > 0f ? size : Fonts.Get(TextStyle.Body).FontSize / Fonts.Scale;
        var font = Fonts.For(TextStyle.Body, pixels);
        var width = MeasureAt(text, pixels).X;
        var x = align switch
        {
            Align.Center => position.X - width * 0.5f,
            Align.Right => position.X - width,
            _ => position.X,
        };
        var at = new Vector2(MathF.Round(x), MathF.Round(position.Y));

        if (outline)
        {
            var edge = C(new Vector4(0f, 0f, 0f, colour.W * 0.85f));
            foreach (var offset in OutlineOffsets)
                _list.AddText(font, pixels, at + offset, edge, text);
        }

        _list.AddText(font, pixels, at, C(colour), text);
    }

    /// <summary>Size of <paramref name="text"/> drawn by <see cref="TextAt"/> at <paramref name="size"/> pixels (0 = body size).</summary>
    public static Vector2 MeasureAt(string text, float size = 0f)
    {
        var pixels = size > 0f ? size : Fonts.Get(TextStyle.Body).FontSize / Fonts.Scale;
        var font = Fonts.For(TextStyle.Body, pixels);
        return font.CalcTextSizeA(pixels, float.MaxValue, 0f, text);
    }
}
