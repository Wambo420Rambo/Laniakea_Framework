using Laniakea.Rendering;

namespace Laniakea.Host;

// The first and last work with the backend.
internal sealed partial class MenuRuntime
{
    private bool _shutdown;

    /// <summary>
    /// Frees everything this app made with the backend (its pictures). Called
    /// once when the app closes, on the render thread, while the backend still works.
    /// </summary>
    public void Shutdown()
    {
        Context.MakeCurrent();
        _shutdown = true;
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
        Fonts.Load(_backend, _skin.Theme, _skin.Scale);
        Textures.Attach(_backend);
        CreateTarget();
    }
}
