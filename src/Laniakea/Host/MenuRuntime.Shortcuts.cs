using Laniakea.Model;

namespace Laniakea.Host;

internal sealed partial class MenuRuntime
{
    private readonly List<(Key Key, string Name)> _bindings = [];
    private readonly List<(string Text, bool Conflict)> _shortcuts = [];
    internal IReadOnlyList<(string Text, bool Conflict)> Shortcuts => _shortcuts;

    // Include off-screen rows and named configs. Only rebuild display strings
    // when the assignments actually change, including changes made by import.
    internal void CheckShortcuts()
    {
        var index = 0;
        var changed = false;
        Add(_options.MenuKey, "Menu");
        Add(_options.PanicKey, "Panic");
        foreach (var row in _hotkeyRows) Add(row.Hotkey!.Key, row.Member!.Name);
        foreach (var row in _bindRows)
            if (row.Member!.Get() is Bind bind && bind.Mode is BindMode.Hold or BindMode.Toggle && !Context.IsReserved(bind.Key))
                Add(bind.Key, row.Member.Name);
        if (_pages is not null)
            foreach (var (name, key) in _pages.Configs.Hotkeys) Add(key, name);

        if (!changed && index == _bindings.Count) return;
        _bindings.RemoveRange(index, _bindings.Count - index);
        _shortcuts.Clear();
        var counts = new Dictionary<Key, int>();
        foreach (var (key, _) in _bindings) counts[key] = counts.GetValueOrDefault(key) + 1;
        var warned = new HashSet<Key>();
        foreach (var (key, name) in _bindings)
        {
            var conflict = counts[key] > 1;
            _shortcuts.Add(($"{Keys.Name(key)}   {name}", conflict));
            if (!conflict || !warned.Add(key)) continue;
            var names = string.Join(", ", _bindings.Where(binding => binding.Key == key).Select(binding => binding.Name));
            Notice($"{Keys.Name(key)} is assigned to {names}", NoticeKind.Info);
        }

        void Add(Key key, string name)
        {
            if (key == Key.None) return;
            if (index == _bindings.Count) { _bindings.Add((key, name)); changed = true; }
            else if (_bindings[index] != (key, name)) { _bindings[index] = (key, name); changed = true; }
            index++;
        }
    }
}
