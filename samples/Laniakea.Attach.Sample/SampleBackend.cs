using ImGuiNET;

namespace Laniakea.Attach.Sample;

/// <summary>
/// What Laniakea UI needs from your program: pictures, fonts, the monitor's scale and a
/// way to stop. Laniakea UI calls every method on the thread that calls
/// <c>frame.Draw()</c> (and <c>menu.Attach</c>), so nothing here needs a lock.
/// </summary>
internal sealed unsafe class SampleBackend(Dx11Renderer renderer, ToolWindow window) : ILaniakeaBackend
{
    private Action? _pendingFonts;

    /// <summary>A picture (profile, [Picture], background): upload the RGBA pixels, return ImGui's texture id.</summary>
    public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => renderer.CreateTexture(rgba, width, height);

    /// <summary>Called a frame after the picture was last drawn.</summary>
    public void DestroyTexture(IntPtr texture) => renderer.DestroyTexture(texture);

    /// <summary>
    /// New fonts (at start, after a UI-scale or theme change). Laniakea UI asks during a
    /// frame, but ImGui's atlas can't change between NewFrame and Render, so the
    /// request waits for <see cref="ApplyFonts"/> before the next frame.
    /// </summary>
    public bool RebuildFonts(Action addFonts)
    {
        if (_pendingFonts is not null) return false; // Laniakea UI asks again next frame
        _pendingFonts = addFonts;
        return true;
    }

    /// <summary>Call before <c>ImGui.NewFrame()</c>: clears the atlas, lets Laniakea UI add its fonts, uploads it.</summary>
    public void ApplyFonts()
    {
        if (_pendingFonts is not { } addFonts) return;
        _pendingFonts = null;
        var io = ImGui.GetIO();
        io.Fonts.Clear();
        io.NativePtr->FontDefault = null;
        addFonts();
        renderer.UploadFonts();
    }

    /// <summary>Windows' scaling of the window's monitor, read every frame: the menu grows on a 150 % monitor.</summary>
    public float DpiScale => window.DpiScale;

    /// <summary>Unload, the panic key or <c>menu.Stop()</c>: end the program's loop.</summary>
    public void Close()
    {
        _pendingFonts = null;
        window.Close();
    }
}
