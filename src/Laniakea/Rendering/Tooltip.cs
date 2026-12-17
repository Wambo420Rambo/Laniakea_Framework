using System.Numerics;
using ImGuiNET;

namespace Laniakea.Rendering;

/// <summary>
/// Hover help in the theme's popup colours (set each frame by <see cref="Apply"/>),
/// wrapped to a readable width.
/// </summary>
public static class Tooltip
{
    private const float WrapWidth = 280f;

    /// <summary>Shows <paramref name="text"/> as a themed tooltip at the mouse this frame.</summary>
    public static void Show(string text) => ShowLabel(null, text, false);

    internal static void ShowLiteral(string text) => ShowLabel(null, text, false, literal: true);

    internal static void ShowLabel(string? label, string? description, bool reset, bool literal = false)
    {
        ImGui.BeginTooltip();
        UiScale.Track(ImGui.GetWindowDrawList());
        ImGui.SetWindowFontScale(1f / Fonts.Scale);
        ImGui.PushTextWrapPos(WrapWidth);
        var app = Host.LaniakeaContext.Current;
        if (label is not null) ImGui.TextUnformatted(app.Tr(label));
        if (description is not null) ImGui.TextUnformatted(literal ? description : app.Tr(description));
        if (reset) ImGui.TextUnformatted(app.Tr("Right-click to reset this setting"));
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    /// <summary>Gives ImGui's own windows (tooltips) the theme's colours. Call once per frame.</summary>
    internal static void Apply(Theme t)
    {
        var style = ImGui.GetStyle();
        style.WindowPadding = new Vector2(10f, 7f);
        style.WindowRounding = t.FrameRadius;
        style.PopupRounding = t.FrameRadius;
        style.WindowBorderSize = 1f;
        style.PopupBorderSize = 1f;
        style.Colors[(int)ImGuiCol.PopupBg] = t.Popup with { W = 0.98f };
        style.Colors[(int)ImGuiCol.Border] = t.Line2;
        style.Colors[(int)ImGuiCol.Text] = t.Ink;
        style.Colors[(int)ImGuiCol.NavCursor] = t.Accent2;
    }
}
