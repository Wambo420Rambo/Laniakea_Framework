using System.Numerics;
using ImGuiNET;

namespace Laniakea.Rendering;

public readonly partial struct Painter
{
    /// <summary>Size of <paramref name="text"/> in the given font.</summary>
    public static Vector2 Measure(TextStyle style, string text) => Measure(Fonts.Get(style), text);

    /// <summary>
    /// Draws text vertically centred in <paramref name="box"/>. Text wider
    /// than the box is cut off at its right edge.
    /// </summary>
    public void Text(TextStyle style, Rect box, string text, Vector4 colour, Align align = Align.Left)
        => Literal(style, box, Host.LaniakeaContext.Current.Tr(text), colour, align);

    internal static Vector2 MeasureLiteral(TextStyle style, string text)
    {
        var font = Fonts.Get(style);
        return font.CalcTextSizeA(Pixels(font), float.MaxValue, 0f, text);
    }

    // Already localized strings and user data (filenames, names, numeric values).
    internal void Literal(TextStyle style, Rect box, string text, Vector4 colour, Align align = Align.Left)
        => Text(Fonts.Get(style), box, text, colour, align);

    /// <summary>Like <see cref="Text(TextStyle, Rect, string, Vector4, Align)"/>, from the large copy of the font: for text that is scaled up afterwards (<see cref="ScaleSince"/>).</summary>
    internal void TextForScaling(TextStyle style, float scale, Rect box, string text, Vector4 colour)
    {
        // Never clipped: the clip would stay at the unscaled size and cut the scaled text.
        var font = Fonts.For(style, Fonts.Get(style).FontSize / Fonts.Scale * scale);
        TextAt(font, new Vector2(box.X, box.Y + (box.H - Measure(font, text).Y) * 0.5f), text, colour);
    }

    /// <summary>The size <see cref="TextForScaling"/> lays <paramref name="text"/> out at.</summary>
    internal static Vector2 MeasureForScaling(TextStyle style, float scale, string text) =>
        Measure(Fonts.For(style, Fonts.Get(style).FontSize / Fonts.Scale * scale), text);

    private void Text(ImFontPtr font, Rect box, string text, Vector4 colour, Align align)
    {
        if (box.W <= 0 || box.H <= 0) return;
        var size = font.CalcTextSizeA(Pixels(font), float.MaxValue, 0f, text);
        var x = align switch
        {
            Align.Center => box.X + (box.W - size.X) * 0.5f,
            Align.Right => box.Right - size.X,
            _ => box.X,
        };
        var y = box.Y + (box.H - size.Y) * 0.5f;

        var overflows = size.X > box.W + 0.5f;
        if (overflows) PushClip(box);
        AddAlignedText(font, new Vector2(x, y), colour, text);
        if (overflows) PopClip();
    }

    // Fonts are baked at the UI scale; layout sizes are at 100 %.
    // Menu text goes through the app's Translate (LaniakeaOptions.Translate) both when
    // measured and when drawn, so layouts fit the translated text.
    private static Vector2 Measure(ImFontPtr font, string text)
        => font.CalcTextSizeA(Pixels(font), float.MaxValue, 0f, Host.LaniakeaContext.Current.Tr(text));

    private void TextAt(ImFontPtr font, Vector2 position, string text, Vector4 colour)
        => AddAlignedText(font, position, colour, Host.LaniakeaContext.Current.Tr(text));

    private void AddAlignedText(ImFontPtr font, Vector2 position, Vector4 colour, string text)
    {
        var snapped = UiScale.Snap(position);
        // ImGui truncates the text origin in layout space. Restore the fractional
        // part before UiScale.End, translating the whole run without changing UVs.
        var anchor = UiScale.Rounded(snapped);
        var first = _list.VtxBuffer.Size;
        _list.AddText(font, Pixels(font), anchor, C(colour), text);
        UiScale.Translate(_list, first, snapped - anchor);
    }

    private static float Pixels(ImFontPtr font) => Fonts.LayoutSize(font);

    // ── Pictures ────────────────────────────────────────────────────────
}
