using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// A body model and a list of body parts for a <see cref="Zone"/> field:
/// click a part or a row to pick it. <see cref="Zones"/> names the parts to
/// offer (all seven if left out). It fills its card's width, so give it a
/// section of its own.
/// <code>
/// [Section("Target", Column = 1)]
/// [ZonePicker(Zones = [Zone.Head, Zone.Chest, Zone.Arms, Zone.Legs])] public Zone Target = Zone.Head;
/// </code>
/// </summary>
public sealed class ZonePickerAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <summary>The parts offered. Order doesn't matter; the list runs head to legs.</summary>
    public Zone[]? Zones { get; set; }

    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        var zones = Zones is { Length: > 0 } offered ? offered : Enum.GetValues<Zone>();
        if (zones.Any(zone => !Enum.IsDefined(zone)))
            throw new NotSupportedException("names a zone that doesn't exist");
        return new ZonePickerControl(zones.Distinct().Order().ToArray());
    }
}
