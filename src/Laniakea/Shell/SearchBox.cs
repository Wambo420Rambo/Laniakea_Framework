using System.Numerics;
using ImGuiNET;
using Laniakea.Input;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Shell;

/// <summary>
/// The sidebar's "Jump to..." field (reference <c>DrawSearchField</c>) and its
/// results. Ctrl+K focuses it, typing lists matching pages and settings in
/// place of the page list, ↑/↓ pick, Enter or a click jumps, Esc clears.
/// </summary>
internal sealed class SearchBox(Skin skin, MenuModel model, Interaction interaction)
{
    private static readonly string[] ResultIds = Enumerable.Range(0, 64).Select(i => "##result" + i).ToArray();

    private Theme t => skin.Theme;

    private const float ResultHeight = 40f;

    private readonly SearchIndex _index = new(model, interaction.Context);
    private string _query = "";
    private string _lastQuery = "";
    private bool _focusNextFrame;
    private bool _typing; // last frame: the field had the keyboard
    private int _selected;
    private int _first;
    private IReadOnlyList<SearchResult> _results = [];

    /// <summary>True while there is a query, so the sidebar shows results instead of pages.</summary>
    public bool Active => !string.IsNullOrWhiteSpace(_query);

    /// <summary>Empties the field and its results (the menu was hidden, so it reopens on the page list, not a stale search).</summary>
    public void Clear()
    {
        _query = _lastQuery = "";
        _results = [];
        _selected = 0;
        _first = 0;
        _typing = false;
        _focusNextFrame = false;
    }

    internal static int ScrollStart(int first, int selected, int capacity, int count)
    {
        if (capacity < 1 || count <= capacity) return 0;
        var start = Math.Clamp(first, selected - capacity + 1, selected);
        return Math.Clamp(start, 0, count - capacity);
    }

    /// <summary>Draws the field. Returns the result to jump to when Enter was pressed.</summary>
    public SearchResult? DrawField(Painter p, Rect field)
    {
        var io = ImGui.GetIO();
        if (!interaction.PopupOpen && io.KeyCtrl && ImGui.IsKeyPressed(ImGuiKey.K))
            _focusNextFrame = true;

        var typing = _typing && !interaction.PopupOpen;
        var hovered = ImGui.IsMouseHoveringRect(field.Min, field.Max) && !interaction.PopupOpen;
        p.Fill(field, typing ? Painter.WithAlpha(t.Accent, 0.06f) : t.Hover, t.FrameRadius);
        p.Border(field, typing ? t.AccentLine : hovered ? t.Line2 : t.Line, t.FrameRadius);
        p.Icon(Icon.Search, new Rect(field.X + t.ItemInset, field.Center.Y - 7f, 14f, 14f), t.Ink3);

        var badgeWidth = MathF.Max(36f, Painter.Measure(TextStyle.Caption, "Ctrl K").X + 6f); // a theme may have a bigger caption font
        var badge = new Rect(field.Right - t.ItemInset - badgeWidth, field.Center.Y - 9f, badgeWidth, 18f);
        p.Fill(badge, t.Hover, t.BadgeRadius);
        p.Border(badge, t.Line, t.BadgeRadius);
        p.Text(TextStyle.Caption, badge, "Ctrl K", t.Ink3, Align.Center);

        var input = new Rect(field.X + 30f, field.Y, badge.X - field.X - 36f, field.H);
        if (_query.Length == 0)
            p.Text(TextStyle.Caption, input, "Jump to...", t.Ink3);

        if (interaction.PopupOpen)
        {
            if (_query.Length > 0) p.Text(TextStyle.Caption, input, _query, t.Ink);
            return null;
        }

        var enter = DrawInput(input);
        UpdateResults();
        var cap = _results.Count;
        if (_typing && cap > 0)
        {
            if (ImGui.IsKeyPressed(ImGuiKey.DownArrow)) _selected = Math.Min(_selected + 1, cap - 1);
            if (ImGui.IsKeyPressed(ImGuiKey.UpArrow)) _selected = Math.Max(_selected - 1, 0);
        }
        _selected = Math.Clamp(_selected, 0, Math.Max(0, cap - 1));

        return enter && cap > 0 ? Finish(_results[_selected]) : null;
    }

    private bool DrawInput(Rect input)
    {
        var enter = TextInput.Draw("##search", input, ref _query, 63, TextStyle.Caption, t.Ink, t.AccentTint,
            out var active, _focusNextFrame, ImGuiInputTextFlags.EscapeClearsAll, editing: _typing);
        _focusNextFrame = false;
        _typing = active;
        interaction.Typing |= active;
        return enter;
    }

    private void UpdateResults()
    {
        var query = _query.Trim();
        // Re-query while active: ShowIf can change without any model or query edit.
        var results = _index.Find(query, int.MaxValue);
        if (!string.Equals(query, _lastQuery, StringComparison.OrdinalIgnoreCase))
            _first = _selected = 0;
        else if (!ReferenceEquals(results, _results))
        {
            var selected = RetainSelection(_results, _selected, results);
            _first = Math.Max(0, _first + (selected - _selected));
            _selected = selected;
        }

        _lastQuery = query;
        _results = results;
    }

    internal static int RetainSelection(IReadOnlyList<SearchResult> before, int index, IReadOnlyList<SearchResult> after)
    {
        if (after.Count == 0 || before.Count == 0) return 0;
        var selected = before[Math.Clamp(index, 0, before.Count - 1)];
        for (var i = 0; i < after.Count; i++)
            if (selected.SameTarget(after[i])) return i;
        return Math.Clamp(index, 0, after.Count - 1);
    }

    /// <summary>Draws the results in the page list's place. Returns the one clicked.</summary>
    public SearchResult? DrawResults(Painter p, Rect list)
    {
        if (_results.Count == 0)
        {
            _first = 0;
            p.Text(TextStyle.Caption, new Rect(list.X + t.ItemInset, list.Y, list.W, t.GroupLabelHeight), "No matches.", t.Ink3);
            return null;
        }

        SearchResult? clicked = null;
        var y = list.Y;
        var capacity = Math.Min(ResultIds.Length, (int)((list.H + t.NavItemGap) / (ResultHeight + t.NavItemGap)));
        var io = ImGui.GetIO();
        if (io.MouseWheel != 0 && list.Contains(io.MousePos) && !interaction.PopupOpen)
            _selected = Math.Clamp(_selected - Math.Sign(io.MouseWheel) * 3, 0, _results.Count - 1);
        _first = ScrollStart(_first, _selected, capacity, _results.Count);
        for (var i = _first; i < _results.Count && i - _first < capacity; i++)
        {
            var result = _results[i];
            var item = new Rect(list.X, y, list.W, ResultHeight);
            var hovered = false;
            if (!interaction.PopupOpen && Interact.Clicked(ResultIds[i - _first], item, list, out hovered))
                clicked = result;
            if (hovered)
            {
                if (io.MouseDelta != Vector2.Zero) _selected = i;
                Interact.HandCursor();
            }

            var selected = i == _selected;
            if (selected) p.Fill(item, t.AccentTint, t.FrameRadius);

            var iconTop = item.Center.Y - t.NavIconSize * 0.5f;
            p.Icon(result.Row is null ? result.Page.Icon : Icon.Sliders,
                new Rect(item.X + t.ItemInset, iconTop, t.NavIconSize, t.NavIconSize), selected ? t.Accent : t.Ink3);
            var textX = item.X + t.ItemInset * 2f + t.NavIconSize;
            p.Text(TextStyle.Body, new Rect(textX, item.Y + 3f, item.Right - textX - 4f, 19f), result.Title, selected ? t.Ink : t.Ink2);
            p.Literal(TextStyle.Caption, new Rect(textX, item.Y + 21f, item.Right - textX - 4f, 16f), result.Location(interaction.Context), t.Ink3);
            y += ResultHeight + t.NavItemGap;
        }


        return clicked is null ? null : Finish(clicked);
    }

    // After a jump the field empties. (Enter and a click on a result both
    // end ImGui's editing, so the cleared text sticks.)
    private SearchResult Finish(SearchResult result)
    {
        _query = _lastQuery = "";
        _results = [];
        _selected = 0;
        _typing = false;
        return result;
    }
}
