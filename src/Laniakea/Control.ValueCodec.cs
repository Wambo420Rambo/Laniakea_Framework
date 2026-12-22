using System.Text.Json.Nodes;
using Laniakea.Model;

namespace Laniakea;

public abstract partial class Control<T>
{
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

    internal sealed override JsonNode? Save(MemberBinding? member) => ToJson(member!.Get<T>());

    internal sealed override bool Load(MemberBinding? member, JsonNode? json)
    {
        if (member is null) return false;
        if (json is null)
        {
            // An explicit null (a missing key never gets here): a reference or Nullable<T>
            // value saved as null loads as null; a plain value type keeps its value.
            // A null saved for a value that is null now (an empty [Text] string) matches it.
            if (!LoadsNull) return member.Get<T>() is null;
            member.Set<T>(default!);
            Sanitize(member);
            return true;
        }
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

    internal sealed override bool TryCopySaved(JsonNode json, out object? value)
    {
        value = null;
        T copy = default!;
        if (!DecodeCopy(json, ref copy))
        {
            // A control using the default JSON format may require an
            // existing object to update. Seed it from detached JSON and
            // still require the control to accept and round-trip the value.
            try
            {
                if (Persistence.ValueJson.Read<T>(json) is not { } seed || !DecodeCopy(json, ref seed) ||
                    !JsonNode.DeepEquals(ToJson(seed), json)) return false;
                copy = seed;
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                return false;
            }
        }
        value = copy;
        return true;
    }

    private bool DecodeCopy(JsonNode json, ref T copy)
    {
        try { return FromJson(json, ref copy) && copy is not null; }
        catch (Exception error) when (error is not OutOfMemoryException) { return false; }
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

    /// <summary>
    /// True when an explicit JSON null is a value this control loads: a <c>Nullable&lt;T&gt;</c> number,
    /// or a control that says so (<c>[Picture]</c>, where null is "no picture"). A reference such as a
    /// <c>string</c>, <c>Bind</c> or list keeps its value: app code relies on it not being null, and a
    /// file or a shared config code must not be able to change that.
    /// </summary>
    internal virtual bool LoadsNull => Nullable.GetUnderlyingType(typeof(T)) is not null;

    internal sealed override bool AcceptsNull => LoadsNull;

    internal sealed override void Restore(MemberBinding member, object? value)
    {
        if (value is T typed) Load(member, ToJson(typed));
        else if (value is null && default(T) is null) member.Set<T>(default!);
    }
}
