namespace Laniakea.Customization;

/// <summary>
/// The wordmarks' slanted font comes with Windows, so the sample ships no font files. A mod that needs the same
/// look everywhere puts its own (licensed) files next to the exe instead: <c>SemiBold = "Fonts/MyFont.ttf"</c>.
/// </summary>
public static class SampleFonts
{
    /// <summary>A bold italic for the wordmarks, Laniakea UI's own font for the rest.</summary>
    public static FontFiles Files => new() { SemiBold = Windows("segoeuiz.ttf") };

    // Null when this Windows doesn't have the file: Laniakea UI then uses its own font.
    private static string? Windows(string file)
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), file);
        return File.Exists(path) ? path : null;
    }
}
