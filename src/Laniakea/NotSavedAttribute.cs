namespace Laniakea;

/// <summary>
/// A setting that lives for this session only: the row works as usual (and
/// raises <c>Changed</c>), but its value is never written to the settings file,
/// saved configs or config codes, so every launch starts from the class
/// default. For switches that should never come back on by themselves.
/// Its hotkey, if it has one, is still saved.
/// <code>[Toggle, NotSaved] public bool Immortality;</code>
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false)]
public sealed class NotSavedAttribute : Attribute;
