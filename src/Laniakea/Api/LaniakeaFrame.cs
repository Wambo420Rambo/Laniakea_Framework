using Laniakea.Host;

namespace Laniakea;

/// <summary>
/// The menu running inside your own ImGui program, from
/// <see cref="LaniakeaApp{TSettings}.Attach"/>. Call <see cref="Draw"/> once per frame.
/// <code>
/// var frame = menu.Attach(myBackend);   // on your render thread, before the first frame
/// // each frame, after ImGui.NewFrame():
/// frame.Draw();
/// </code>
/// </summary>
public sealed class LaniakeaFrame
{
    private readonly MenuRuntime _runtime;
    private readonly Func<bool> _running;

    internal LaniakeaFrame(MenuRuntime runtime, Func<bool> running)
    {
        _runtime = runtime;
        _running = running;
    }

    /// <summary>False once the menu has closed; <see cref="Draw"/> then does nothing.</summary>
    public bool IsRunning => _running();

    /// <summary>Draws one frame of Laniakea UI (your OnDraw, the menu, notifications) into the current ImGui frame.</summary>
    public void Draw()
    {
        if (_running()) _runtime.Frame();
    }
}

/// <summary>
/// Passes everything to your backend. The first time it is closed, Laniakea UI
/// frees what it made with it, closes it, then finishes the app (save, OnClose, Closed).
/// </summary>
internal sealed class ClosingBackend(ILaniakeaBackend inner, Action releasing, Action finished) : ILaniakeaBackend
{
    private int _closed;

    public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => inner.CreateTexture(rgba, width, height);

    public void DestroyTexture(IntPtr texture) => inner.DestroyTexture(texture);

    public bool RebuildFonts(Action addFonts) => inner.RebuildFonts(addFonts);

    public float DpiScale => inner.DpiScale;

    public void Close()
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0) return;
        try
        {
            try
            {
                releasing();
            }
            catch (Exception releaseError)
            {
                // A failed resource release must not skip the host's own shutdown.
                try { inner.Close(); }
                catch (Exception closeError) { throw new AggregateException(releaseError, closeError); }
                throw;
            }
            inner.Close();
        }
        finally
        {
            finished();
        }
    }
}
