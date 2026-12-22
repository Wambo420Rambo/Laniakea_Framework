namespace Laniakea;

/// <summary>
/// The name a setting is saved under in the settings file and in configs,
/// instead of the member's own name. Rename a field and keep its old name here,
/// and users keep their setting:
/// <code>[Toggle, SavedAs("immortal")] public bool Immortality;</code>
/// A file that still has the setting under the member's own name is read too.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false)]
public sealed class SavedAsAttribute(string name) : Attribute
{
    /// <summary>The name in the file.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(name)
        ? throw new ArgumentException("[SavedAs] needs a name.", nameof(name))
        : name;
}
