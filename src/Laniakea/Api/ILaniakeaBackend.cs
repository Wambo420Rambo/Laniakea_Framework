namespace Laniakea;

/// <summary>
/// What Laniakea UI needs from the program that runs ImGui. Laniakea UI's own overlay
/// (<see cref="LaniakeaApp{TSettings}.Start"/>) is one; to draw the menu inside
/// your own ImGui program instead (DX11, DX12, OpenGL, ...), implement this and
/// use <see cref="LaniakeaApp{TSettings}.Attach"/>.
/// </summary>
/// <remarks>
/// Every method is called on your render thread, between frames or inside one.
/// Input comes from ImGui's IO as your backend fills it; keys are also read
/// from Windows directly, so the menu key works while the menu is hidden.
/// </remarks>
public interface ILaniakeaBackend
{
    /// <summary>
    /// Uploads a picture: <paramref name="rgba"/> holds <paramref name="width"/> ×
    /// <paramref name="height"/> pixels, 4 bytes each (red, green, blue, alpha),
    /// rows top to bottom. Returns the ImGui texture id to draw it with.
    /// </summary>
    IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height);

    /// <summary>Frees a texture from <see cref="CreateTexture"/>. Called a frame after its last use.</summary>
    void DestroyTexture(IntPtr texture);

    /// <summary>
    /// Asks for a new font atlas before the next frame: clear <c>ImGui.GetIO().Fonts</c>,
    /// call <paramref name="addFonts"/> (it adds Laniakea UI's fonts), then build and
    /// upload the atlas texture as your ImGui backend does. Return false if an
    /// earlier request is still waiting; Laniakea UI asks again later.
    /// </summary>
    bool RebuildFonts(Action addFonts);

    /// <summary>
    /// Windows' scaling of the monitor the menu is drawn on: 1 at 100 %, 1.5 at
    /// 150 %. Read every frame, so a window moved to another monitor follows.
    /// Laniakea UI's own overlay returns <c>GetDpiForWindow / 96</c>; the default is 1.
    /// The menu takes the larger of this and its screen-height scale.
    /// </summary>
    float DpiScale => 1f;

    /// <summary>Ends the program's overlay: the user pressed Unload or the panic key, or your code called Stop.</summary>
    void Close();
}
