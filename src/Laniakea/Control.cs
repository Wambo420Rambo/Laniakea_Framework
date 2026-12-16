using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Laniakea.Model;

namespace Laniakea;

/// <summary>
/// Draws the control on the right of a row. Derive from <see cref="Control{T}"/>,
/// where <c>T</c> is the type of field the control edits.
/// </summary>
public abstract class Control
{
    // Only Control<T> (and Laniakea UI's own placeholder) derive from this.
    private protected Control() { }

    /// <summary>Height of the control in pixels. One row by default.</summary>
    public virtual float Height(Theme theme) => theme.RowHeight;

    /// <summary>True for a control that takes the whole width of the card, with no label.</summary>
    public virtual bool Wide => false;

    /// <summary>
    /// For a <see cref="Wide"/> control that is the card's content: as the
    /// first row of a card with a heading, its <see cref="ControlContext.Bounds"/>
    /// start at the heading line, so it can put things beside the heading
    /// (like the Aim point card's profile chip), and the card doesn't fold.
    /// False (the default): it sits under the heading like any row.
    /// </summary>
    public virtual bool FillsCard => false;

    /// <summary>
    /// Written to the settings file and to configs. False for a control that is
    /// only an action or a view (buttons, labels, separators).
    /// </summary>
    public virtual bool Saved => true;

    /// <summary>
    /// True for a control that only reads its member: a get-only property or a
    /// readonly field is then fine.
    /// </summary>
    public virtual bool ReadOnly => false;

    /// <summary>
    /// Saved but never shown on a page, like <c>[Saved]</c>: the row stays in the
    /// settings file and in configs.
    /// </summary>
    public virtual bool Hidden => false;

    /// <summary>The field type this control edits, or null if it works with any.</summary>
    internal abstract Type? ValueType { get; }

    /// <summary>Reads the field, draws, writes the field back (and reports the change) if the value changed.</summary>
    internal abstract void Draw(ControlContext context, MemberBinding? member);

    /// <summary>Puts a value set from code back inside what the control allows (a slider's range). Nothing by default.</summary>
    internal virtual void Sanitize(MemberBinding member) { }

    /// <summary>The member's value as JSON, for the settings file.</summary>
    internal abstract JsonNode? Save(MemberBinding? member);

    /// <summary>Puts a saved value back, kept in range. False if it doesn't fit (the member keeps its value).</summary>
    internal abstract bool Load(MemberBinding? member, JsonNode? json);

    // Check an import without touching the live settings or running a setter.
    internal virtual bool TryPrepare(JsonNode json, out object? value, out JsonNode? canonical)
    {
        value = canonical = null;
        return false;
    }

    /// <summary>Puts back a value the change tracker kept (for undo), as a fresh copy.</summary>
    internal abstract void Restore(MemberBinding member, object? value);
}

/// <summary>A control that edits a field of type <typeparamref name="T"/>.</summary>
public abstract class Control<T> : Control
{
    // Typed operations and JSON metadata for T, made from code (Native AOT), once per T.
    static Control() => TypeOps.Add<T>();

    /// <summary>
    /// Draws the control inside <see cref="ControlContext.Bounds"/> and handles
    /// input. Change <paramref name="value"/> to change the setting.
    /// </summary>
    public abstract void Draw(ControlContext context, ref T value);

    /// <summary>
    /// How the value is written to the settings file. The default handles
    /// numbers, bools, strings, enums (by name), <c>Vector4</c> and plain
    /// classes or structs with public fields. Override both this and
    /// <see cref="FromJson"/> for a value that can't be saved that way.
    /// </summary>
    public virtual JsonNode? ToJson(T value) => Persistence.ValueJson.Write(value);

    /// <summary>
    /// Reads a saved value into <paramref name="value"/>. Return false if
    /// <paramref name="json"/> doesn't fit; the setting then keeps its default.
    /// </summary>
    public virtual bool FromJson(JsonNode json, ref T value)
    {
        if (Persistence.ValueJson.Read<T>(json) is not { } loaded) return false;
        value = loaded;
        return true;
    }

    /// <summary>
    /// Puts <paramref name="value"/> back inside what the control allows (a
    /// slider's range, an offered option). Runs after a value is loaded from a
    /// file, a config or a code, and after your code changes settings with
    /// <c>Set</c>. Nothing by default.
    /// </summary>
    public virtual void Sanitize(ref T value) { }

    internal sealed override void Sanitize(MemberBinding member)
    {
        var value = member.Get<T>();
        var before = value;
        Sanitize(ref value);
        if (!EqualityComparer<T>.Default.Equals(before, value)) member.Set<T>(value);
    }

    internal sealed override Type ValueType => typeof(T);

    internal sealed override JsonNode? Save(MemberBinding? member) => ToJson(member!.Get<T>());

    internal sealed override bool Load(MemberBinding? member, JsonNode? json)
    {
        if (json is null || member is null) return false;
        var value = member.Get<T>();
        try
        {
            if (!FromJson(json, ref value)) return false;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Any value FromJson can't read (a hand-edited file, a custom control's
            // own exception, NotSupportedException from System.Text.Json) keeps the
            // default: one bad value must never stop the menu from starting.
            return false;
        }

        member.Set<T>(value);
        Sanitize(member);
        return true;
    }

    internal sealed override bool TryPrepare(JsonNode json, out object? value, out JsonNode? canonical)
    {
        value = canonical = null;
        try
        {
            T candidate = default!;
            if (!FromJson(json, ref candidate)) return false;
            NormalizePreview(ref candidate);
            canonical = ToJson(candidate);
            value = candidate;
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return false;
        }
    }

    internal virtual void NormalizePreview(ref T value) => Sanitize(ref value);

    internal sealed override void Restore(MemberBinding member, object? value)
    {
        if (value is T typed) Load(member, ToJson(typed));
        else if (value is null && default(T) is null) member.Set<T>(default!);
    }

    internal sealed override void Draw(ControlContext context, MemberBinding? member)
    {
        if (member is null) return;
        var value = member.Get<T>();
        var before = value;
        Draw(context, ref value);
        if (EqualityComparer<T>.Default.Equals(before, value)) return;

        member.Set<T>(value);
        context.Changed();
    }
}
