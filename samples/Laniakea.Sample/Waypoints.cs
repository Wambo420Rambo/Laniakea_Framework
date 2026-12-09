using Laniakea;

/// <summary>One item of the Waypoints list: its own attributes make the inline editor.</summary>
public sealed class Waypoint
{
    [Text] public string Name = "New point";
    [Slider(0, 100, Format = "0")] public float X = 50;
    [Slider(0, 100, Format = "0")] public float Y = 50;
    [Toggle] public bool ShowOnRadar = true;
}

/// <summary>A settings class used as a card ("Route" on the Waypoints page). Saved as "Route.Loop" and so on.</summary>
public sealed class RouteSettings
{
    // The items come from code and are read again each time the dropdown opens.
    [Dropdown(ItemsFrom = nameof(RouteNames), Label = "Route")]
    public string Active = "Default";

    [Toggle] public bool Loop = true;

    [Slider(0.5f, 3f, Format = "0.0x")] public float Speed = 1f;

    public IEnumerable<string> RouteNames =>
        Directory.Exists("routes")
            ? Directory.EnumerateFiles("routes", "*.json").Select(Path.GetFileNameWithoutExtension).OfType<string>().Prepend("Default")
            : ["Default"];
}
