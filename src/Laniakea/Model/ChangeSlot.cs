using System.Collections;
using System.Text.Json.Nodes;

namespace Laniakea.Model;

/// <summary>One row's last seen value, to tell whether it changed since.</summary>
internal abstract class ChangeSlot
{
    /// <summary>True if the value differs from the last one seen; then remembers the new one.</summary>
    public abstract bool Refresh(out object? before, out object? now);

    /// <summary>True for a slot whose check serialises an object (the slow path); false for a plain value slot.</summary>
    public virtual bool TracksObject => false;

    internal virtual bool CopyScalar(object root) => false;

    internal virtual ControlSnapshot? OldSnapshot => null;
    internal virtual ControlSnapshot? CurrentSnapshot => null;
    internal virtual ListMembership? OldMembership => null;

    internal virtual bool SameMembership(object? live) => true;

    public static ChangeSlot For(Row row)
    {
        var type = row.Member!.Type;
        if (type.IsValueType || type == typeof(string))
            return TypeOps.For(type).Slot(row.Member);
        return new JsonSlot(row);
    }

    // Numbers, bools, enums, vectors, strings: compared as themselves, no boxing until they differ.
    internal sealed class ValueSlot<T>(MemberBinding member) : ChangeSlot
    {
        private T _last = member.Get<T>();

        internal override bool CopyScalar(object root)
        {
            if (typeof(T) != typeof(string) && System.Runtime.CompilerServices.RuntimeHelpers.IsReferenceOrContainsReferences<T>())
                return false;
            member.CopyValueTo<T>(root);
            return true;
        }

        public override bool Refresh(out object? before, out object? now)
        {
            // A nested settings object set to null: nothing to compare until it is back.
            if (member.TargetOrNull is null)
            {
                before = now = null;
                return false;
            }

            var value = member.Get<T>();
            if (EqualityComparer<T>.Default.Equals(value, _last))
            {
                before = now = null;
                return false;
            }

            before = _last;
            now = value;
            _last = value;
            return true;
        }
    }

    // Objects can be edited in place, so their saved JSON is compared, and the old value is kept as a copy.
    private sealed class JsonSlot : ChangeSlot
    {
        private readonly Row _row;
        private ControlSnapshot _current;
        private object? _copy;
        private ControlSnapshot? _oldSnapshot;
        private ListMembership? _membership;
        private ListMembership? _oldMembership;

        public override bool TracksObject => true;
        internal override ControlSnapshot? OldSnapshot => _oldSnapshot;
        internal override ControlSnapshot CurrentSnapshot => _current;
        internal override ListMembership? OldMembership => _oldMembership;
        internal override bool SameMembership(object? live) => _membership is null || _membership.Matches((IList?)live);

        public JsonSlot(Row row)
        {
            _row = row;
            var node = _row.Control.Save(_row.Member!);
            var live = _row.Member!.Get();
            _current = Remember(node, Encode(node, live));
            if (row.Control is Lists.IListItemSource) _membership = new ListMembership((IList?)live);
        }

        // The JSON is made every check; the copy only when it changed (it is the slow part).
        public override bool Refresh(out object? before, out object? now)
        {
            if (_row.Member!.TargetOrNull is null)
            {
                before = now = null;
                return false;
            }

            var node = _row.Control.Save(_row.Member!);
            before = _copy;
            now = _row.Member!.Get();
            var json = Encode(node, now);
            var structuralEdit = TrackMembership(now);
            if (json == _current.Json && !structuralEdit) return false;
            // Keep the serialized form even if a Changed handler edits the
            // detached OldValue. The same snapshot also identifies late changes.
            _oldSnapshot = _current;
            _current = Remember(node, json);
            return true;
        }

        private bool TrackMembership(object? live)
        {
            _oldMembership = null;
            if (_membership is not { } previous || previous.Matches((IList?)live)) return false;
            var current = (IList?)live;
            _membership = new ListMembership(current);
            // Whole-list replacements follow the normal JSON history. A
            // membership edit must keep the original item instances alive
            // so earlier item edits still undo against the right objects.
            if (!previous.IsSameListOrNull(current)) return false;
            _oldMembership = previous;
            return true;
        }

        private static string? Encode(JsonNode? node, object? live) =>
            live is null ? null : node?.ToJsonString() ?? "null";

        private ControlSnapshot Remember(JsonNode? node, string? json)
        {
            _copy = null;
            var canRestore = json is null || (node is not null && _row.Control.TryCopySaved(node, out _copy));
            return new ControlSnapshot(json, canRestore);
        }
    }
}

internal sealed record ControlSnapshot(string? Json, bool CanRestore)
{
    internal object? DetachedValue(Control control) =>
        CanRestore && Json is not null && JsonNode.Parse(Json) is { } node &&
        control.TryCopySaved(node, out var value) ? value : null;
}
