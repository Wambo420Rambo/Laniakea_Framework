using System.Text.Json;
using Laniakea.Persistence;

namespace Laniakea.Model;

/// <summary>One row's last seen value, to tell whether it changed since.</summary>
internal abstract class ChangeSlot
{
    /// <summary>True if the value differs from the last one seen; then remembers the new one.</summary>
    public abstract bool Refresh(out object? before, out object? now);

    /// <summary>True for a slot whose check serialises an object (the slow path); false for a plain value slot.</summary>
    public virtual bool TracksObject => false;

    internal virtual bool CopyScalar(object root) => false;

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
        private string _json;
        private object? _copy;

        public override bool TracksObject => true;

        public JsonSlot(Row row)
        {
            _row = row;
            _json = Json();
            _copy = Copy(_json);
        }

        // The JSON is made every check; the copy only when it changed (it is the slow part).
        public override bool Refresh(out object? before, out object? now)
        {
            var json = Json();
            before = _copy;
            now = _row.Member!.Get();
            if (json == _json) return false;
            (_json, _copy) = (json, Copy(json));
            return true;
        }

        private string Json() => _row.Control.Save(_row.Member!)?.ToJsonString() ?? "null";

        private object? Copy(string json)
        {
            var member = _row.Member!;
            if (member.Get() is null) return null;
            try
            {
                return ValueJson.Read(json, member.Type);
            }
            catch (Exception error) when (error is JsonException or NotSupportedException or InvalidOperationException)
            {
                return null;
            }
        }
    }
}
