using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// Saves a field or property in the settings file and in configs without
/// showing a row for it: lists, dictionaries, records, anything
/// System.Text.Json can write.
/// <code>[Saved] public List&lt;Waypoint&gt; Points = [];</code>
/// </summary>
public sealed class SavedAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <inheritdoc/>
    public override Control CreateControl(Type valueType) =>
        Model.TypeOps.For(valueType).SavedOnly();
}
