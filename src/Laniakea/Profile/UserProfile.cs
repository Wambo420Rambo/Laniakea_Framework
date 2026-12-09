namespace Laniakea;

/// <summary>
/// Who is using the menu: a name, a short line under it, and a picture.
/// Edited with <c>[Profile]</c> and shown at the bottom of the sidebar.
/// <code>
/// [Profile] public UserProfile Profile = new() { Name = "operator" };
/// </code>
/// </summary>
public sealed class UserProfile
{
    /// <summary>The user's name.</summary>
    public string Name { get; set; } = "operator";

    /// <summary>The smaller line under the name.</summary>
    public string Tagline { get; set; } = "local · session";

    /// <summary>
    /// The picture: a file name next to the exe (a picked picture is copied
    /// there as <c>app-avatar.png</c>), a full path, or null for the default avatar.
    /// </summary>
    public string? Picture { get; set; }
}
