using System.Numerics;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// Pictures for your own controls, pages and drawing: PNG, JPG, BMP and GIF
/// (animated GIFs play by themselves), loaded once and kept on the GPU, the
/// file dialog the built-in picture controls use, and the files picked with it.
/// Use on the menu's thread (inside a control, a page or OnDraw).
/// <code>if (Pictures.TryGet(path, out var texture, out var size))
///     painter.Image(rect, texture, size, radius: 6f);</code>
/// </summary>
public static class Pictures
{
    /// <summary>
    /// The picture at <paramref name="path"/> as a texture to draw with
    /// <see cref="Painter.Image"/>, or false if there is none or it can't be read.
    /// Loaded once and kept until <see cref="Forget"/>; a file that couldn't be
    /// read is retried when it changes on disk. Up to 16 MB.
    /// </summary>
    public static bool TryGet(string? path, out IntPtr texture, out Vector2 size) => Textures.TryGet(path, out texture, out size);

    /// <summary>Drops the picture at <paramref name="path"/> from the GPU (it was replaced or removed). Freed next frame.</summary>
    public static void Forget(string? path) => Textures.Forget(path);

    /// <summary>Opens Windows' picture dialog for <paramref name="context"/>'s control. Collect the result with <see cref="TryTakeChosen"/>.</summary>
    public static void Choose(ControlContext context) => PictureDialog.Open(context.Id);

    /// <summary>
    /// True once, on the frame after the dialog opened by <see cref="Choose"/>
    /// closed. <paramref name="path"/> is the picked file, or null if it was cancelled.
    /// </summary>
    public static bool TryTakeChosen(ControlContext context, out string? path) => PictureDialog.TryTake(context.Id, out path);

    /// <summary>
    /// Copies a picked picture into the picture folder as <paramref name="baseName"/>
    /// (plus its extension) and returns what to save: just that file name, so
    /// the settings hold no personal paths. With <see cref="LaniakeaOptions.StorePickedPictures"/>
    /// off, the picked path is returned unchanged. If copying fails, the full path is returned.
    /// </summary>
    public static string Keep(string pickedPath, string baseName) =>
        Host.LaniakeaContext.Current.StorePickedPictures ? PictureFiles.Store(pickedPath, baseName) : pickedPath;

    /// <summary>
    /// The same as <see cref="Keep(string, string)"/>, into <paramref name="targetFolder"/>
    /// instead of the configured picture folder.
    /// </summary>
    public static string Keep(string pickedPath, string targetFolder, string baseName) =>
        Host.LaniakeaContext.Current.StorePickedPictures ? PictureFiles.Store(pickedPath, targetFolder, baseName) : pickedPath;

    /// <summary>The full path for a value <see cref="Keep"/> returned (a full path stays as it is), or null for none.</summary>
    public static string? PathOf(string? saved) => PictureFiles.Resolve(saved);

    /// <summary>Deletes the copy <see cref="Keep"/> made for <paramref name="saved"/> (a full path to elsewhere is left alone).</summary>
    public static void Delete(string? saved, string baseName) => PictureFiles.Delete(saved, baseName);
}
