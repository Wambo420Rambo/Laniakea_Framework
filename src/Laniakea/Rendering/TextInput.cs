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
    // ImGui's limit is a UTF-8 buffer: 4 characters is 4 bytes for "abcd" but 8 for "äöüß".
    // The buffer is made big enough for any maxChars characters (3 bytes each at most; a
    // 4-byte code point is two chars), and the character limit is kept by an edit callback.
    private static readonly unsafe ImGuiInputTextCallback Limit = LimitChars;

    internal static uint BufferFor(int maxChars) => (uint)Math.Max(1, maxChars) * 3u + 1u;

    // An idle box only shows its text: a buffer that just fits it (as small as before for ASCII) keeps
    // ImGui.NET's copy on the stack. Only a box that can take keys gets room for maxChars of any script.
    private static uint IdleBuffer(string text, int maxChars) =>
        (uint)Math.Max(Math.Max(1, maxChars) + 1, System.Text.Encoding.UTF8.GetByteCount(text ?? "") + 1);

    /// <summary>
    /// Edits <paramref name="text"/> in <paramref name="box"/>. Returns true on
    /// Enter. <paramref name="active"/> is true while the box has the keyboard.
    /// <paramref name="maxChars"/> is the most characters it takes.
    /// </summary>
    public static bool Draw(string id, Rect box, ref string text, int maxChars, TextStyle style, Vector4 ink, Vector4 selection,
        out bool active, bool focus = false, ImGuiInputTextFlags flags = ImGuiInputTextFlags.None, bool editing = false)
    {
        if (focus) ImGui.SetKeyboardFocusHere();

        var font = Fonts.Get(style);
        var fontSize = font.FontSize / Fonts.Scale;
        const float PadY = 4f;
        var inkOrigin = new Vector2(box.X, box.Y + (box.H - fontSize) * 0.5f);
        var snapped = UiScale.Snap(inkOrigin);
        var anchor = UiScale.Rounded(snapped);
        var list = ImGui.GetWindowDrawList();
        var first = list.VtxBuffer.Size;
        ImGui.SetCursorScreenPos(new Vector2(UiScale.Active ? anchor.X : box.X, anchor.Y - PadY));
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
        try
        {
            // The callback only while the box can take keys: passing a delegate to ImGui allocates, and an idle frame must not.
            text ??= "";
            var before = text;
            var limit = LimitFor(text, maxChars);
            var enter = editing || focus
                ? ImGui.InputText(id, ref text, BufferFor(limit), flags | ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.CallbackEdit, Limit, limit)
                : ImGui.InputText(id, ref text, IdleBuffer(text, maxChars), flags | ImGuiInputTextFlags.EnterReturnsTrue);
            UiScale.Translate(list, first, snapped - anchor);
            if (text != before) text = Clip(text, limit); // only what the user typed is cut
            active = ImGui.IsItemActive();
            if (ImGui.IsItemHovered()) ImGui.SetMouseCursor(ImGuiMouseCursor.TextInput);
            return enter;
        }
        finally
        {
            ImGui.PopStyleColor(5);
            ImGui.PopStyleVar(2);
            ImGui.SetWindowFontScale(1f);
            ImGui.PopFont();
        }
    }

    /// <summary>A text box of several lines filling <paramref name="box"/> (Enter makes a new line). Returns true while it changes.</summary>
    public static bool DrawMultiline(string id, Rect box, ref string text, int maxChars, Vector4 ink, Vector4 selection, out bool active, bool editing = false)
    {
        // ImGui draws multiline input in a child window with its own draw
        // list, outside UiScale.End. Give that child physical coordinates.
        var scale = UiScale.Active ? UiScale.Value : 1f;
        var io = ImGui.GetIO();
        var mouse = io.MousePos;
        var delta = io.MouseDelta;
        if (UiScale.Active)
        {
            var min = UiScale.Rounded(UiScale.ToScreen(box.Min));
            var max = UiScale.Rounded(UiScale.ToScreen(box.Max));
            if (max.X <= min.X || max.Y <= min.Y) { active = false; return false; }
            box = Rect.FromPoints(min, max);
            ImGui.PushClipRect(min, max, false);
            io.MousePos = UiScale.RealMouse;
            io.MouseDelta = UiScale.RealMouseDelta;
        }
        try
        {
            return Multiline(id, box, ref text, maxChars, ink, selection, out active, editing, scale);
        }
        finally
        {
            if (UiScale.Active)
            {
                io.MousePos = mouse;
                io.MouseDelta = delta;
                ImGui.PopClipRect();
            }
        }
    }

    private static bool Multiline(string id, Rect box, ref string text, int maxChars, Vector4 ink, Vector4 selection,
        out bool active, bool editing, float scale)
    {
        ImGui.SetCursorScreenPos(box.Min);
        ImGui.PushFont(Fonts.Get(TextStyle.Body));
        ImGui.SetWindowFontScale(scale / Fonts.Scale);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, UiScale.Rounded(new Vector2(8f, 6f) * scale));
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.Text, ink);
        ImGui.PushStyleColor(ImGuiCol.TextSelectedBg, selection);
        try
        {
            text ??= "";
            var before = text;
            var limit = LimitFor(text, maxChars);
            var changed = editing
                ? ImGui.InputTextMultiline(id, ref text, BufferFor(limit), box.Size, ImGuiInputTextFlags.CallbackEdit, Limit, limit)
                : ImGui.InputTextMultiline(id, ref text, IdleBuffer(text, maxChars), box.Size);
            if (text != before) text = Clip(text, limit);
            active = ImGui.IsItemActive();
            if (ImGui.IsItemHovered()) ImGui.SetMouseCursor(ImGuiMouseCursor.TextInput);
            return changed;
        }
        finally
        {
            ImGui.PopStyleColor(3);
            ImGui.PopStyleVar(2);
            ImGui.SetWindowFontScale(1f);
            ImGui.PopFont();
        }
    }

    /// <summary>
    /// The most characters an edit may leave: <paramref name="maxChars"/>, or the text's own length
    /// when it is already longer (set by code, a file or an older MaxLength). Such a text is shown
    /// and kept whole; typing can't make it longer, deleting works as usual.
    /// </summary>
    internal static int LimitFor(string? text, int maxChars) => Math.Max(Math.Max(1, maxChars), text?.Length ?? 0);

    // An edit the callback didn't see (the frame a box takes the keyboard): cut it to the limit.
    internal static string Clip(string text, int maxChars)
    {
        maxChars = Math.Max(1, maxChars);
        if (text.Length <= maxChars) return text;
        return text[..(char.IsHighSurrogate(text[maxChars - 1]) ? maxChars - 1 : maxChars)];
    }

    // Drop excess characters just before the caret, or at the end if necessary.
    private static unsafe int LimitChars(ImGuiInputTextCallbackData* data)
    {
        if (data->EventFlag != ImGuiInputTextFlags.CallbackEdit) return 0;
        var buffer = new ReadOnlySpan<byte>(data->Buf, data->BufTextLen);
        var maxChars = (int)(nint)data->UserData; // the limit rides along as the callback's user data
        var excess = System.Text.Encoding.UTF8.GetCharCount(buffer) - maxChars;
        if (excess <= 0) return 0;

        var pointer = new ImGuiInputTextCallbackDataPtr(data);
        var end = Math.Clamp(data->CursorPos, 0, data->BufTextLen);
        var start = end;
        var removed = 0;
        while (removed < excess && start > 0)
        {
            var lead = start - 1;
            while (lead > 0 && (buffer[lead] & 0xC0) == 0x80) lead--;
            removed += start - lead == 4 ? 2 : 1;
            start = lead;
        }
        if (removed >= excess)
        {
            pointer.DeleteChars(start, end - start);
            return 0;
        }

        // The caret was too near the start: keep the first maxChars characters.
        var keep = 0;
        for (var chars = 0; keep < buffer.Length;)
        {
            var next = keep + 1;
            while (next < buffer.Length && (buffer[next] & 0xC0) == 0x80) next++;
            var width = next - keep == 4 ? 2 : 1;
            if (chars + width > maxChars) break;
            chars += width;
            keep = next;
        }
        pointer.DeleteChars(keep, buffer.Length - keep);
        return 0;
    }
}