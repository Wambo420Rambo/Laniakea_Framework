namespace Laniakea.Bridge;

/// <summary>
/// One of the menu's settings, read through <see cref="LaniakeaLink.Setting{T}"/>.
/// Safe to read from any thread.
/// </summary>
public sealed class LinkSetting<T>
{
    private readonly LaniakeaLink _link;

    internal LinkSetting(LaniakeaLink link, string name, T fallback)
    {
        _link = link;
        Name = name;
        Fallback = fallback;
    }

    /// <summary>The setting's name in the menu, "Card.Name" for a nested one.</summary>
    public string Name { get; }

    /// <summary>What <see cref="Value"/> returns while the menu isn't connected, or when it has no such setting or the value doesn't convert.</summary>
    public T Fallback { get; }

    /// <summary>The menu's current value, or <see cref="Fallback"/>.</summary>
    public T Value => _link.Read(this);

    /// <inheritdoc/>
    public override string ToString() => Name + " = " + Value;

    // Owned by LaniakeaLink and only touched under its lock.
    internal object? Entry;
    internal int Generation;
    internal int Version = -1;
    internal T Parsed = default!;
    internal bool Ok;
}
