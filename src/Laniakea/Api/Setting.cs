using Laniakea.Model;

namespace Laniakea;

/// <summary>
/// One setting, looked up once: read it, change it and watch it without naming
/// it again. Get one with <see cref="LaniakeaApp{TSettings}.Setting{TValue}"/>, keep it,
/// and use it from a game loop: it costs no lookup and allocates no expression per call.
/// <code>var fov = menu.Setting(s =&gt; s.Fov);
/// fov.Set(60);                         // safe from any thread, like menu.Set
/// float now = fov.Value;               // the current value
/// using var watch = fov.Watch(v =&gt; Apply(v));</code>
/// </summary>
/// <typeparam name="TValue">The member's type.</typeparam>
public sealed class Setting<TValue>
{
    private readonly IReadOnlyList<Row> _rows;
    private readonly MemberBinding _member;
    private readonly Action<Action> _onMenuThread;
    private readonly ChangeTracker _changes;
    private readonly Action<string, Action<object?>, Action<IDisposable>> _watch;

    internal Setting(IReadOnlyList<Row> rows, Action<Action> onMenuThread, ChangeTracker changes,
        Action<string, Action<object?>, Action<IDisposable>> watch)
    {
        _rows = rows;
        _member = rows[0].Member!;
        _onMenuThread = onMenuThread;
        _changes = changes;
        _watch = watch;
    }

    /// <summary>The setting's name: <c>"Fov"</c>, or <c>"Aim.Fov"</c> in a nested settings card.</summary>
    public string Name => _member.Name;

    /// <summary>
    /// The current value, read from the settings object. The same thread rules
    /// as reading the field. For composite values, lists or a group of settings,
    /// read the app's Snapshot instead. Copying a reference does not copy a list.
    /// </summary>
    public TValue Value => _member.Get<TValue>();

    /// <summary>
    /// Changes the setting: like <c>menu.Set(s =&gt; s.Fov, value)</c>. Safe from any
    /// thread; kept in range, reported as <see cref="ChangeReason.Code"/>, saved.
    /// While a nested settings object is <c>null</c>, it does nothing.
    /// </summary>
    public void Set(TValue value) => _onMenuThread(() =>
    {
        if (_member.Target is null) return;
        _member.Set(value);
        foreach (var row in _rows)
            if (row.Control.Saved) row.Control.Sanitize(row.Member!);
        _changes.CheckAndSettle(ChangeReason.Code, _rows);
    });

    /// <summary>Calls <paramref name="handler"/> with the new value each time the setting changes, on the menu's thread. Dispose the result to stop.</summary>
    public IDisposable Watch(Action<TValue> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        IDisposable? subscription = null;
        _watch(Name, value => handler((TValue)value!), s => subscription = s);
        return subscription!;
    }

    /// <inheritdoc/>
    public override string ToString() => $"{Name} = {Value}";
}
