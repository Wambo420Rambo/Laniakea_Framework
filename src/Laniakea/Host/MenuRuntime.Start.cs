using Laniakea.Rendering;

namespace Laniakea.Host;

// The first and last work with the backend.
internal sealed partial class MenuRuntime
{
    private bool _shutdown;
    private bool _initialFontsRequested;

    internal void StopDrawing()
    {
        _shutdown = true;
        Context.Textures.AcceptsReads = false;
    }

    internal bool UsedTexturesThisFrame => Context.Textures.LastFrameUsed is { } frame &&
        ImGuiNET.ImGui.GetCurrentContext() != IntPtr.Zero && frame == ImGuiNET.ImGui.GetFrameCount();

    /// <summary>
    /// Frees everything this app made with the backend (its pictures). Called
    /// once when the app closes, on the render thread, while the backend still works.
    /// </summary>
    public void Shutdown()
    {
        Context.MakeCurrent();
        StopDrawing();
        Textures.ReleaseAll();
    }

    /// <summary>Once, on the render thread, before the first frame: asks for the fonts and hands the backend to the picture cache.</summary>
    public void Start()
    {
        Context.MakeCurrent();
        Input.Keyboard.ForgetTaps(); // a key pressed before the menu started is no tap for it
        _pages?.Apply(_skin);
        _wantedScale = _skin.Scale;
        _wantedSizes = (_skin.Theme.TitleFontSize, _skin.Theme.BodyFontSize, _skin.Theme.CaptionFontSize);
        (Context.Fonts.Glyphs, Context.Fonts.Files) = (_options.Glyphs, _options.Fonts);
        RequestInitialFonts();
        Textures.Attach(_backend, trackFrameUse: _backend is ClosingBackend);
        CreateTarget();
    }

    private void RequestInitialFonts() => _initialFontsRequested = Fonts.Load(_backend, _skin.Theme, _skin.Scale);
}
