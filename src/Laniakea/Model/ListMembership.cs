using System.Collections;

namespace Laniakea.Model;

// A structural list edit changes positions, not the contents of the objects.
// Retain those instances so undo can reattach them without invalidating the
// existing bindings or overwriting a value edited before the structural change.
internal sealed class ListMembership
{
    private readonly IList? _list;
    private readonly object?[] _items;

    public ListMembership(IList? list)
    {
        _list = list;
        _items = new object?[list?.Count ?? 0];
        for (var i = 0; i < _items.Length; i++) _items[i] = list![i];
    }

    public bool IsSameListOrNull(IList? list) => _list is null || list is null || ReferenceEquals(_list, list);

    public bool Matches(IList? list)
    {
        if (!ReferenceEquals(_list, list) || _items.Length != (list?.Count ?? 0)) return false;
        for (var i = 0; i < _items.Length; i++)
            if (!ReferenceEquals(_items[i], list![i])) return false;
        return true;
    }

    public void Restore(MemberBinding member)
    {
        if (_list is not null && !Matches(_list))
        {
            _list.Clear();
            foreach (var item in _items) _list.Add(item);
        }

        if (!ReferenceEquals(member.Get(), _list)) member.Set((object?)_list);
    }
}
