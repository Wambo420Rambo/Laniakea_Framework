using System.Numerics;
using ImGuiNET;

namespace Laniakea.Rendering;

/// <summary>
/// An invisible ImGui text box laid over a field Laniakea UI draws itself, so the
/// field keeps Laniakea UI's look while ImGui handles typing, the caret, selection
/// and copy/paste. Used by the search field and by text controls.
/// </summary>
internal static class TextInput
{
    /// <summary>
    /// Edits <paramref name="text"/> in <paramref name="box"/>. Returns true on
    /// Enter. <paramref name="active"/> is true while the box has the keyboard.
    /// </summary>
    public static bool Draw(string id, Rect box, ref string text, uint maxLength, TextStyle style, Vector4 ink, Vector4 selection,
        out bool active, bool focus = false, ImGuiInputTextFlags flags = ImGuiInputTextFlags.None)
    {
        if (focus) ImGui.SetKeyboardFocusHere();

        var font = Fonts.Get(style);
        var fontSize = font.FontSize / Fonts.Scale;
        const float PadY = 4f;
        ImGui.SetCursorScreenPos(new Vector2(box.X, MathF.Round(box.Y + (box.H - fontSize) * 0.5f - PadY)));
        ImGui.SetNextItemWidth(box.W);
        ImGui.PushFont(font);
        ImGui.SetWindowFontScale(1f / Fonts.Scale);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(0f, PadY));
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.Text, ink);
        ImGui.PushStyleColor(ImGuiCol.TextSelectedBg, selection);
        var enter = ImGui.InputText(id, ref text, maxLength, flags | ImGuiInputTextFlags.EnterReturnsTrue);
        active = ImGui.IsItemActive();
        if (ImGui.IsItemHovered()) ImGui.SetMouseCursor(ImGuiMouseCursor.TextInput);
        ImGui.PopStyleColor(5);
        ImGui.PopStyleVar(2);
        ImGui.SetWindowFontScale(1f);
        ImGui.PopFont();
        return enter;
    }

    /// <summary>A text box of several lines filling <paramref name="box"/> (Enter makes a new line). Returns true while it changes.</summary>
    public static bool DrawMultiline(string id, Rect box, ref string text, uint maxLength, Vector4 ink, Vector4 selection, out bool active)
    {
        var font = Fonts.Get(TextStyle.Body);
        ImGui.SetCursorScreenPos(box.Min);
        ImGui.PushFont(font);
        ImGui.SetWindowFontScale(1f / Fonts.Scale);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(8f, 6f));
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.Text, ink);
        ImGui.PushStyleColor(ImGuiCol.TextSelectedBg, selection);
        var changed = ImGui.InputTextMultiline(id, ref text, maxLength, box.Size);
        active = ImGui.IsItemActive();
        if (ImGui.IsItemHovered()) ImGui.SetMouseCursor(ImGuiMouseCursor.TextInput);
        ImGui.PopStyleColor(5);
        ImGui.PopStyleVar(2);
        ImGui.SetWindowFontScale(1f);
        ImGui.PopFont();
        return changed;
    }
}
