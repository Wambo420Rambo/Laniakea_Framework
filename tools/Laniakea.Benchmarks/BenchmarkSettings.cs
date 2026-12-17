using Laniakea;

namespace Laniakea.Benchmarks;

/// <summary>The smallest complete menu: scenario A only needs a menu that can be hidden.</summary>
public sealed class SmallSettings
{
    [Page("Main")]
    [Section("General")]
    [Toggle] public bool On;
    [Slider(0, 100, Label = "Value")] public float Value = 50;
    [Dropdown("Off", "Low", "High")] public int Mode;
}

/// <summary>The bridge's row: a large range so every iteration has a unique value.</summary>
public sealed class BridgeSettings
{
    [Page("Bridge")]
    [Section("Values")]
    [Slider(0, 1_000_000_000, Label = "Value")] public int Value;
    [Toggle] public bool On;
    [Text(MaxLength = 8192)] public string SlowReaderText = "";
}
