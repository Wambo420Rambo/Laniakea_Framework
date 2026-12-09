namespace Laniakea;

/// <summary>
/// Your own icons, by name, from picture files. Give them to pages and cards
/// with <c>IconName</c>, to code pages with <see cref="PageList.Add"/>, or draw
/// them with <see cref="Rendering.Painter.Icon(string, Rendering.Rect, System.Numerics.Vector4)"/>.
/// Draw them white on a transparent background: they take the colour they
/// are drawn with, like Laniakea UI's own icons.
/// <code>CustomIcons.Add("skull", "icons/skull.png");
/// [Page("Kills", IconName = "skull")]</code>
/// </summary>
public static class CustomIcons
{
    /// <summary>Makes <paramref name="name"/> draw <paramref name="picturePath"/> (PNG, JPG, BMP or GIF). Adding a name again replaces it.</summary>
    public static void Add(string name, string picturePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(picturePath);
        var icons = Host.LaniakeaContext.Current.Icons;
        lock (icons) icons[name] = picturePath;
    }

    /// <summary>Forgets <paramref name="name"/>; pages using it show their <see cref="Icon"/> again.</summary>
    public static void Remove(string name)
    {
        var icons = Host.LaniakeaContext.Current.Icons;
        lock (icons) icons.Remove(name);
    }

    /// <summary>Whether <paramref name="name"/> was added.</summary>
    public static bool Has(string name)
    {
        var icons = Host.LaniakeaContext.Current.Icons;
        lock (icons) return icons.ContainsKey(name);
    }

    /// <summary>The picture behind <paramref name="name"/>, or null.</summary>
    internal static string? PathOf(string? name)
    {
        if (name is null) return null;
        var icons = Host.LaniakeaContext.Current.Icons;
        lock (icons) return icons.GetValueOrDefault(name);
    }
}
