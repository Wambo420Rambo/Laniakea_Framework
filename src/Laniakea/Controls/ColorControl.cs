using System.Numerics;
using Laniakea.Configs;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// Colour field for a <c>Vector4</c> (RGBA, 0–1): a swatch and the hex code,
/// which the user can type over (the swatch updates as they type). Clicking
/// the swatch opens a picker: saturation/brightness square, hue bar and
/// opacity bar, all draggable, plus Copy and Paste for hex codes
/// (<c>#7C6BFF</c>, or <c>#7C6BFF80</c> with opacity).
/// </summary>
internal sealed partial class ColorControl : Control<Vector4>
{
    private const float Padding = 10f;
    private const float SquareHeight = 120f;
    private const float BarHeight = 10f;
    private const float Gap = 10f;
    private const float PickerWidth = 204f;

    // Hue and saturation survive while the colour is grey or black (where RGB can't hold them).
    private readonly TextCache<int> _alpha = new(percent => percent + "%");
    private float _hue;
    private float _saturation;
    private string _typed = "";
    private Vector4 _shown = new(-1f);

    /// <summary>Every channel is clamped to 0–1; a NaN becomes 0 and an infinity its end of the range.</summary>
    public override void Sanitize(ref Vector4 value) =>
        value = new Vector4(Channel(value.X), Channel(value.Y), Channel(value.Z), Channel(value.W));

    private static float Channel(float value) => float.IsNaN(value) ? 0f : Math.Clamp(value, 0f, 1f);

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref Vector4 value)
    {
        var theme = context.Theme;
        var painter = context.Painter;
        var field = context.Bounds;

        // The swatch opens the picker; the code next to it is a text box (type "#3218FB" and the swatch follows).
        var button = new Rect(field.X, field.Y, field.H + 4f, field.H);
        if (context.Clicked(button, out var hovered))
            context.TogglePopup();
        var open = context.PopupOpen;

        painter.Fill(button, open ? theme.AccentTint : hovered ? theme.HoverStrong : theme.Hover, theme.FrameRadius);
        painter.Border(button, open || hovered ? theme.AccentLine : theme.Line, theme.FrameRadius);
        DrawSwatch(painter, theme, new Rect(button.Center.X - 8f, button.Center.Y - 8f, 16f, 16f), value);

        if (value != _shown) (_typed, _shown) = (Hex(value), value);
        var box = new Rect(button.Right + 4f, field.Y, field.W - button.W - 4f, field.H);
        if (context.TextField(box, ref _typed, "#RRGGBB", 9, "hex") && TryParseHex(_typed, out var typed))
        {
            value = HasAlpha(_typed) ? typed : typed with { W = value.W };
            _shown = value;
            SyncFrom(value);
        }
        if (value.W < 0.995f)
            painter.Text(TextStyle.Caption, box with { W = box.W - theme.ItemInset }, _alpha.Get((int)MathF.Round(value.W * 100f)), theme.Ink3, Align.Right);

        if (!open)
        {
            SyncFrom(value);
            return;
        }

        var height = Padding + SquareHeight + Gap + BarHeight + Gap + BarHeight + Gap + 22f + Padding;
        var area = new Rect(field.Right - PickerWidth, field.Bottom + 4f, PickerWidth, height);
        using var popup = context.Popup(area);
        value = DrawPicker(popup, theme, value);
    }

    private Vector4 DrawPicker(PopupContext popup, Theme theme, Vector4 value)
    {
        var area = popup.Bounds;
        var painter = popup.Painter;
        var x = area.X + Padding;
        var width = area.W - Padding * 2f;
        var (_, _, brightness) = ToHsv(value);
        var dragged = false;

        // Saturation (left → right) and brightness (top → bottom) for the current hue.
        var square = new Rect(x, area.Y + Padding, width, SquareHeight);
        if (popup.Held(square, out _, "square"))
        {
            dragged = true;
            _saturation = Math.Clamp((popup.Mouse.X - square.X) / square.W, 0f, 1f);
            brightness = 1f - Math.Clamp((popup.Mouse.Y - square.Y) / square.H, 0f, 1f);
        }
        var pure = FromHsv(_hue, 1f, 1f, 1f);
        painter.GradientFill(square, Vector4.One, pure, pure, Vector4.One);
        painter.GradientFill(square, Vector4.Zero, Vector4.Zero, new Vector4(0, 0, 0, 1), new Vector4(0, 0, 0, 1));
        painter.Border(square, theme.Line2);
        var marker = new Vector2(square.X + _saturation * square.W, square.Y + (1f - brightness) * square.H);
        painter.Circle(marker, 5f, theme.Ink, 1.5f, 20);
        painter.Circle(marker, 6.5f, new Vector4(0, 0, 0, 0.5f), 1f, 20);

        // Hue: six blended segments.
        var hueBar = new Rect(x, square.Bottom + Gap, width, BarHeight);
        if (popup.Held(hueBar, out _, "hue"))
        {
            dragged = true;
            _hue = Math.Clamp((popup.Mouse.X - hueBar.X) / hueBar.W, 0f, 0.9999f);
        }
        for (var i = 0; i < 6; i++)
        {
            var from = FromHsv(i / 6f, 1f, 1f, 1f);
            var to = FromHsv((i + 1) / 6f % 1f, 1f, 1f, 1f);
            painter.GradientFill(hueBar with { X = hueBar.X + hueBar.W * i / 6f, W = hueBar.W / 6f }, from, to, to, from);
        }
        DrawBarMarker(painter, theme, hueBar, _hue);

        // Opacity: from transparent to the opaque colour, over a dark backing.
        var alphaBar = new Rect(x, hueBar.Bottom + Gap, width, BarHeight);
        var alpha = value.W;
        if (popup.Held(alphaBar, out _, "alpha"))
        {
            dragged = true;
            alpha = Math.Clamp((popup.Mouse.X - alphaBar.X) / alphaBar.W, 0f, 1f);
        }
        var opaque = FromHsv(_hue, _saturation, brightness, 1f);
        painter.Fill(alphaBar, theme.Surface3);
        painter.GradientFill(alphaBar, opaque with { W = 0f }, opaque, opaque, opaque with { W = 0f });
        DrawBarMarker(painter, theme, alphaBar, alpha);

        // Only a drag makes a new colour; otherwise the value stays exactly as it is.
        var result = dragged ? FromHsv(_hue, _saturation, brightness, alpha) : value;

        // Preview, the code, Copy and Paste.
        var preview = new Rect(x, alphaBar.Bottom + Gap, 22f, 22f);
        DrawSwatch(painter, theme, preview, result);
        var paste = new Rect(x + width - 46f, preview.Y, 46f, 22f);
        var copy = new Rect(paste.X - 4f - 42f, preview.Y, 42f, 22f);
        painter.Text(TextStyle.Caption, new Rect(preview.Right + 6f, preview.Y, copy.X - preview.Right - 8f, preview.H),
            Hex(result), theme.Ink2);

        if (SmallButton(popup, copy, "Copy", "copy"))
            if (!Clipboard.TrySetText(result.W < 0.995f ? HexWithAlpha(result) : Hex(result)))
                Host.Notifications.Show("Clipboard unavailable. Nothing copied.", NoticeKind.Error);
        if (SmallButton(popup, paste, "Paste", "paste") && Clipboard.GetText() is var clipboard && TryParseHex(clipboard, out var pasted))
        {
            // As in the text box: a code without alpha (#RGB, #RRGGBB) keeps the current opacity.
            result = HasAlpha(clipboard) ? pasted : pasted with { W = result.W };
            SyncFrom(result);
        }

        return result;
    }

    private static bool SmallButton(PopupContext popup, Rect area, string text, string part)
    {
        var theme = popup.Theme;
        var clicked = popup.Clicked(area, out var hovered, part);
        popup.Painter.Fill(area, hovered ? theme.HoverStrong : theme.Hover, theme.BadgeRadius);
        popup.Painter.Border(area, hovered ? theme.AccentLine : theme.Line, theme.BadgeRadius);
        popup.Painter.Text(TextStyle.Caption, area, text, hovered ? theme.Ink : theme.Ink2, Align.Center);
        return clicked;
    }

    private static void DrawBarMarker(Painter painter, Theme theme, Rect bar, float at)
    {
        var x = MathF.Round(bar.X + at * bar.W);
        painter.Fill(new Rect(x - 2f, bar.Y - 2f, 4f, bar.H + 4f), theme.Ink, 2f);
        painter.Border(new Rect(x - 2f, bar.Y - 2f, 4f, bar.H + 4f), new Vector4(0, 0, 0, 0.5f), 2f);
    }

    // Opaque half on the left, the real colour (with its opacity) on the right, over a dark backing.
    private static void DrawSwatch(Painter painter, Theme theme, Rect swatch, Vector4 colour)
    {
        painter.Fill(swatch, theme.Surface3, 3f);
        painter.Fill(swatch, colour, 3f);
        painter.Border(swatch, theme.Line2, 3f);
    }

    private void SyncFrom(Vector4 value)
    {
        var (hue, saturation, brightness) = ToHsv(value);
        if (saturation > 0f && brightness > 0f) _hue = hue;
        if (brightness > 0f) _saturation = saturation;
    }

}
