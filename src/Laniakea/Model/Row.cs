namespace Laniakea.Model;

/// <summary>
/// One line of a card: label on the left, control on the right. Usually bound
/// to a settings member; a separator has no member.
/// </summary>
internal sealed class Row
{
    private string _baseId;

    public Row(string label, MemberBinding? member, Control control, string id)
    {
        (Label, Member, Control) = (label, member, control);
        _baseId = id;
        (Id, ControlId, HotkeyId, CogId) = (id, "##row." + id, "##row." + id + ".hotkey", "##cog." + id);
    }

    public string Label { get; }
    public MemberBinding? Member { get; }
    public Control Control { get; }

    // An item row is still its own UI/undo identity; its whole list is the
    // serializable setting. Nested item rows point to their immediate list.
    internal Row? OwningList { get; set; }

    /// <summary>Makes the ImGui ids unique when one row template is drawn for several list items.</summary>
    internal string IdPrefix
    {
        set
        {
            Id = value + _baseId;
            ControlId = "##row." + Id;
            HotkeyId = "##row." + Id + ".hotkey";
            CogId = "##cog." + Id;
        }
    }

    // Changed only during model construction, before controls receive an ID.
    internal void DisambiguateId(string id)
    {
        _baseId = id;
        IdPrefix = "";
    }

    /// <summary>Unique UI identity within its menu. Independent of the member path and saved name.</summary>
    public string Id { get; private set; }

    /// <summary>The ImGui ids of the row's control and hotkey chip, made once (not every frame).</summary>
    public string ControlId { get; private set; }

    public string HotkeyId { get; private set; }

    public string CogId { get; private set; }

    /// <summary>One line of help, shown on hover and found by search.</summary>
    public string? Description { get; init; }

    /// <summary>The settings class's <c>OnChange</c> method for this row, called with the new value.</summary>
    public Action<object?>? OnChange { get; init; }

    /// <summary>The row's hotkey (toggles and buttons only), or null.</summary>
    public Hotkey? Hotkey { get; init; }

    /// <summary>Set when the menu is built, or between frames by <c>menu.ShowIf</c>.</summary>
    public Condition? ShowIf { get; set; }

    /// <summary>Set when the menu is built, or between frames by <c>menu.EnableIf</c>.</summary>
    public Condition? EnableIf { get; set; }

    /// <summary>The row whose options cog shows this one, or null.</summary>
    public Row? Parent { get; set; }

    /// <summary>Rows shown under this one when its options cog is open.</summary>
    public List<Row> Options { get; } = [];

    /// <summary>The options cog is open (not saved).</summary>
    public bool Expanded { get; set; }

    /// <summary>Settings file section: "settings" for the developer's class, "menu" for the built-in pages.</summary>
    public string Store { get; init; } = "settings";

    /// <summary>Written to the settings file and to configs.</summary>
    public bool Saved => Member is not null && Control.Saved;

    // Search may open a collapsed cog, but must never override ShowIf.
    internal bool Searchable => (ShowIf?.IsMet() ?? true) && (Parent?.Searchable ?? true);

    public bool Visible => (ShowIf?.IsMet() ?? true) && (Parent is null || (Parent.Expanded && Parent.Visible));

    /// <summary>The card's <c>EnableIf</c>, set on every row of the card but the one it reads.</summary>
    public Condition? CardEnableIf { get; set; }

    public bool Enabled => (EnableIf?.IsMet() ?? true) && (CardEnableIf?.IsMet() ?? true) && (Parent?.Enabled ?? true);

    /// <summary>This row, then its options (and theirs) when the cog is open.</summary>
    public IEnumerable<Row> WithOpenOptions()
    {
        yield return this;
        if (!Expanded) yield break;
        foreach (var option in Options)
            foreach (var row in option.WithOpenOptions())
                yield return row;
    }

    /// <summary>Adds this row, then its open options (and theirs), to <paramref name="into"/>: <see cref="WithOpenOptions"/> without allocating.</summary>
    public void AddOpen(List<Row> into)
    {
        into.Add(this);
        if (!Expanded) return;
        for (var i = 0; i < Options.Count; i++) Options[i].AddOpen(into);
    }

    /// <summary>This row and every option under it, open or not (for search and saving).</summary>
    public IEnumerable<Row> WithAllOptions() => Options.SelectMany(o => o.WithAllOptions()).Prepend(this);

    /// <summary>How deep under options cogs this row is (0 for a card row).</summary>
    public int Depth => Parent is null ? 0 : Parent.Depth + 1;
}

/// <summary>
/// What shows or enables rows: a bool member (<c>ShowIf = nameof(Esp)</c>, or
/// <c>"!Esp"</c> for the opposite), or a condition written in code (<c>menu.ShowIf</c>).
/// </summary>
internal sealed class Condition
{
    private readonly MemberBinding? _member;
    private readonly bool _negate;
    private readonly Func<bool>? _test;

    public Condition(MemberBinding member, bool negate) => (_member, _negate) = (member, negate);

    public Condition(Func<bool> test) => _test = test;

    /// <summary>The bool member it reads, or null for a condition in code.</summary>
    public MemberBinding? Member => _member;

    public bool IsMet() => _test is not null ? _test() : _member!.Get<bool>() != _negate;

    /// <summary><paramref name="first"/> and <paramref name="second"/>; just the second when there is no first.</summary>
    public static Condition Both(Condition? first, Condition second) =>
        first is null ? second : new Condition(() => first.IsMet() && second.IsMet());
}
