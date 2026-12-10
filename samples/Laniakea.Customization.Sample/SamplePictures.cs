using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization;

/// <summary>
/// The pictures in the Assets folder. Each method returns false when the file is missing,
/// and the caller draws something plain instead: a menu must work without its pictures.
/// A file of the same name in Assets/Local, which git ignores, is used in its place.
/// </summary>
public static class SamplePictures
{
    public const string AstraBackground = "astra-background.jpg";
    public const string AstraCharacter = "astra-character.png";
    public const string AstraPortrait = "astra-portrait.jpg";
    public const string WayfinderBackground = "wayfinder-background.jpg";
    public const string WayfinderCharacter = "wayfinder-character.png";
    public const string WayfinderView = "wayfinder-view.jpg";

    // Worked out once: a menu asks for its pictures every frame.
    private static readonly Dictionary<string, string> Paths = new[]
        { AstraBackground, AstraCharacter, AstraPortrait, WayfinderBackground, WayfinderCharacter, WayfinderView }
        .ToDictionary(name => name, Find);

    private static string Find(string name)
    {
        var assets = Path.Combine(AppContext.BaseDirectory, "Assets");
        var local = Path.Combine(assets, "Local", name);
        return File.Exists(local) ? local : Path.Combine(assets, name);
    }

    /// <summary>Fills <paramref name="area"/>; what doesn't fit is cut off evenly on both sides.</summary>
    public static bool Cover(Painter painter, string name, Rect area, float radius = 0f, float opacity = 1f)
    {
        if (!Pictures.TryGet(Paths[name], out var texture, out var size)) return false;
        painter.Image(area, texture, size, radius, opacity);
        return true;
    }

    /// <summary>The whole picture, <paramref name="height"/> high, standing on <paramref name="foot"/> (the middle of its lower edge).</summary>
    public static bool Stand(Painter painter, string name, Vector2 foot, float height, float opacity = 1f)
    {
        if (!Pictures.TryGet(Paths[name], out var texture, out var size)) return false;
        var width = height * size.X / size.Y;
        painter.Image(new Rect(foot.X - width * 0.5f, foot.Y - height, width, height), texture, size, opacity: opacity);
        return true;
    }
}
