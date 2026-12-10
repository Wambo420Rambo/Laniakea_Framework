namespace Laniakea.Customization;

/// <summary>The two menus this program can start.</summary>
public enum Mode { Custom, Complex }

/// <summary>Reads the command line, and gives each menu a folder of its own.</summary>
public static class SampleMode
{
    public const string Usage = "Usage: dotnet run -- custom   (Astra)\n       dotnet run -- complex  (Wayfinder)";

    /// <summary>The menu asked for, or null when the arguments name none.</summary>
    public static Mode? Parse(string[] args) => args is [var only]
        ? only.ToLowerInvariant() switch
        {
            "custom" => Mode.Custom,
            "complex" => Mode.Complex,
            _ => null,
        }
        : null;

    /// <summary>Where a menu keeps its settings: data/astra or data/wayfinder next to the exe.</summary>
    public static string DataDirectory(Mode mode) =>
        Path.Combine(AppContext.BaseDirectory, "data", mode == Mode.Custom ? "astra" : "wayfinder");
}
