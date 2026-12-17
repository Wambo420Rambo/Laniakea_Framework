using Laniakea.Host;

namespace Laniakea;

/// <summary>
/// The menu running inside your own ImGui program, from
/// <see cref="LaniakeaApp{TSettings}.Attach"/>. Call <see cref="Draw"/> once per frame.
/// <code>
/// var frame = menu.Attach(myBackend);   // on your render thread, before the first frame
/// // After ImGui.NewFrame():
/// frame.Draw();
/// // After your backend has consumed ImGui's draw data:
/// frame.CompleteFrame();
/// </code>
/// </summary>
public sealed class LaniakeaFrame
{
    private readonly MenuRuntime _runtime;
    private readonly ClosingBackend _backend;
    private readonly Func<bool> _running;
    private readonly Thread _renderThread = Thread.CurrentThread;

    internal LaniakeaFrame(MenuRuntime runtime, ClosingBackend backend, Func<bool> running)
    {
        _runtime = runtime;
        _backend = backend;
        _running = running;
    }

    /// <summary>False once the menu has closed; <see cref="Draw"/> then does nothing.</summary>
    public bool IsRunning => _running();

    /// <summary>Draws one frame of Laniakea UI (your OnDraw, the menu, notifications) into the current ImGui frame.</summary>
    public void Draw()
    {
        RequireRenderThread();
        if (!_running() || !_backend.BeginDraw()) return;
        try { _runtime.Frame(); }
        finally { _backend.EndDraw(); }
    }

    /// <summary>
    /// Call on the host render thread once it has submitted or discarded this frame's draw data.
    /// An in-frame close may leave pictures referenced by that data; this call completes the
    /// close and safely releases them. If omitted, <see cref="Draw"/> in a later ImGui frame
    /// assumes the previous data has already been consumed and completes the close before drawing.
    /// </summary>
    public void CompleteFrame()
    {
        RequireRenderThread();
        _backend.CompleteFrame();
    }

    private void RequireRenderThread()
    {
        if (Thread.CurrentThread != _renderThread)
            throw new InvalidOperationException("Draw and complete frames on the thread that attached the menu.");
    }
}

/// <summary>Defers an in-frame shutdown only when this frame's data still refers to our textures.</summary>
internal sealed class ClosingBackend(ILaniakeaBackend inner, Action stopDrawing, Func<bool> hasFrameTextures,
    Action releasing, Action finished) : ILaniakeaBackend
{
    // Attach, Draw, CompleteFrame and Close all run on the host's render thread.
    private bool _inDraw;
    private bool _requested;
    private bool _closed;

    public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => inner.CreateTexture(rgba, width, height);

    public void DestroyTexture(IntPtr texture) => inner.DestroyTexture(texture);

    public bool RebuildFonts(Action addFonts) => inner.RebuildFonts(addFonts);

    public float DpiScale => inner.DpiScale;

    internal bool BeginDraw()
    {
        if (_inDraw) throw new InvalidOperationException("Draw is already running on the attached menu.");
        if (_requested)
        {
            // Calling Draw twice in the same ImGui frame is not a new safe point.
            if (!hasFrameTextures()) CompleteFrame();
            return false;
        }
        _inDraw = true;
        return true;
    }

    internal void EndDraw()
    {
        _inDraw = false;
        if (_requested && !hasFrameTextures()) CompleteFrame();
    }

    public void Close()
    {
        // A second Dispose between Draw and the host's submission does not
        // supply a safe point. Only CompleteFrame or the next Draw does.
        if (_requested) return;
        _requested = true;
        stopDrawing();
        if (!_inDraw) CompleteFrame();
    }

    internal void CompleteFrame()
    {
        if (_inDraw) throw new InvalidOperationException("Submit or discard the attached frame before completing it.");
        if (!_requested || _closed) return;
        _closed = true;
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
