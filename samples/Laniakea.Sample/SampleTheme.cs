using Laniakea;

/// <summary>The sample's look: the dark theme, bigger than its 800 × 560 default.</summary>
public static class SampleTheme
{
    public static Theme Value { get; } = Themes.Dark with
    {
        WindowWidth     = 1000,
        WindowHeight    = 840,
        LeftColumnWidth = 380,  // two equal columns
        ControlWidth    = 176,
    };
}
