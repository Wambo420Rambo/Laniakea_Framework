using System.Numerics;
using ImGuiNET;
using Laniakea.Input;
using Laniakea.Rendering;

namespace Laniakea;

// Text fields and inline typing.
public readonly partial struct ControlContext
{
    /// <summary>
    /// A one-line text box in <paramref name="area"/>, drawn in the theme's
    /// field style. Returns true on the frames the text changed. While it
    /// has the keyboard the menu key types like any other key (the panic key
    /// still closes the app). <paramref name="placeholder"/> shows while empty.
    /// <paramref name="maxLength"/> is the longest text in characters.
    /// </summary>
    public bool TextField(Rect area, ref string text, string placeholder = "", int maxLength = 64, string part = "")
    {
        text ??= "";
        var theme = Theme;
        var painter = Painter;
        var id = Host.LaniakeaContext.Current.Id(Join(part), ".text");
        var active = _interaction.ActiveText == id;
        var hovered = !_interaction.PopupOpen && VisibleArea.Contains(Mouse) && area.Contains(Mouse);

        painter.Fill(area, active ? Painter.WithAlpha(theme.Accent, 0.06f) : theme.Hover, theme.FrameRadius);
        painter.Border(area, active ? theme.AccentLine : hovered ? theme.Line2 : theme.Line, theme.FrameRadius);

        var inner = new Rect(area.X + theme.ItemInset, area.Y, area.W - theme.ItemInset * 2f, area.H);
        if (text.Length == 0 && !active)
            painter.Text(TextStyle.Body, inner, placeholder, theme.Ink3);

        // Only a field that is fully in view and not under a popup can be typed in.
        var shown = area.Intersect(VisibleArea);
        var editable = Enabled && !_interaction.PopupOpen && shown.W >= area.W - 0.5f && shown.H >= area.H - 0.5f;
        if (!editable)
        {
            if (text.Length > 0) painter.Text(TextStyle.Body, inner, text, theme.Ink);
            if (active) _interaction.ActiveText = null;
            return false;
        }

        var before = text;
        TextInput.Draw(Host.LaniakeaContext.Current.Id("##", id), inner, ref text, (uint)Math.Max(1, maxLength) + 1, TextStyle.Body, theme.Ink, theme.AccentTint,
            out var nowActive);
        if (nowActive)
        {
            _interaction.ActiveText = id;
            _interaction.Typing = true;
        }
        else if (active)
        {
            _interaction.ActiveText = null;
        }

        return text != before;
    }

    /// <summary>True while the <see cref="TextField"/> <paramref name="part"/> has the keyboard.</summary>
    internal bool TextFieldActive(string part = "") => _interaction.ActiveText is { } active && active == Host.LaniakeaContext.Current.Id(Join(part), ".text");

    // ── Click to type ───────────────────────────────────────────────────

    /// <summary>True while the click-to-type box <paramref name="part"/> is open (see <see cref="StartTyping"/>).</summary>
    public bool Typing(string part = "") => _interaction.InlineOwner == Join(part);

    /// <summary>
    /// Opens a click-to-type box holding <paramref name="text"/>, all selected.
    /// Draw it with <see cref="TypeBox"/> every frame while <see cref="Typing"/>.
    /// </summary>
    public void StartTyping(string text, string part = "")
    {
        if (Enabled) _interaction.StartInline(Join(part), text);
    }

    /// <summary>
    /// Draws the open click-to-type box in <paramref name="area"/>. Returns
    /// true once, with the text, when the user presses Enter or clicks away.
    /// Esc closes it without a result. <paramref name="maxLength"/> is the
    /// longest text in characters.
    /// </summary>
    public bool TypeBox(Rect area, out string typed, string part = "", int maxLength = 32)
    {
        typed = "";
        var id = Join(part);
        if (_interaction.InlineOwner != id) return false;
        _interaction.MarkInlineDrawn();

        var theme = Theme;
        Painter.Fill(area, theme.Surface2, theme.FrameRadius);
        Painter.Fill(area, Painter.WithAlpha(theme.Accent, 0.08f), theme.FrameRadius);
        Painter.Border(area, theme.AccentLine, theme.FrameRadius);

        var text = _interaction.InlineText;
        var focus = _interaction.InlineFocus;
        _interaction.InlineFocus = false;
        var inner = new Rect(area.X + 6f, area.Y, area.W - 12f, area.H);
        var enter = TextInput.Draw("##" + id + ".type", inner, ref text, (uint)Math.Max(1, maxLength) + 1, TextStyle.Body, theme.Ink, theme.AccentTint,
            out var active, focus, ImGuiNET.ImGuiInputTextFlags.AutoSelectAll);
        _interaction.InlineText = text;
        _interaction.InlineFrames++;
        if (active)
        {
            _interaction.InlineSeenActive = true;
            _interaction.Typing = true;
        }

        if (ImGui.IsKeyPressed(ImGuiKey.Escape) || (!_interaction.InlineSeenActive && _interaction.InlineFrames > 3))
        {
            _interaction.EndInline();
            return false;
        }

        if (!enter && (active || !_interaction.InlineSeenActive)) return false;
        _interaction.EndInline();
        typed = text;
        return true;
    }

    // ── Popup ───────────────────────────────────────────────────────────
}
