using ImGuiNET;
using Laniakea;
using System.Numerics;

// Compiled into a temporary copy of the template by package-smoke.ps1.
// Exercise the published native library, font atlas and generated settings
// without opening a window, grabbing focus or requiring a GPU.
internal sealed class PackageFrame : ILaniakeaBackend
{
    internal static int Run<T>(LaniakeaApp<T> menu) where T : class
    {
        var context = ImGui.CreateContext();
        var drew = false;
        try
        {
            var io = ImGui.GetIO();
            io.DisplaySize = new Vector2(1920, 1080);
            io.DeltaTime = 1f / 60;
            var backend = new PackageFrame();
            var frame = menu.Attach(backend);
            for (var i = 0; i < 3; i++)
            {
                backend.ApplyFonts();
                ImGui.NewFrame();
                frame.Draw();
                ImGui.Render();
                drew = ImGui.GetDrawData().TotalVtxCount > 0;
#if LANIAKEA_HAS_COMPLETE_FRAME
                frame.CompleteFrame(); // This test discards the draw data after inspecting it.
#endif
            }
        }
        catch (Exception error)
        {
            File.WriteAllText("frame-error.txt", error.ToString());
            return 2;
        }
        finally
        {
            menu.Dispose();
            ImGui.DestroyContext(context);
        }

        if (menu.Error is { } shutdownError) File.WriteAllText("frame-error.txt", shutdownError.ToString());
        return drew && menu.Error is null ? 0 : 1;
    }

    private Action? _pendingFonts;

    // An attached host can receive a new font request mid-draw. ImGui locks
    // the atlas until Render(), so apply queued changes before the next frame.
    public bool RebuildFonts(Action addFonts)
    {
        if (_pendingFonts is not null) return false;
        _pendingFonts = addFonts;
        return true;
    }

    internal void ApplyFonts()
    {
        if (_pendingFonts is not { } addFonts) return;
        _pendingFonts = null;
        var atlas = ImGui.GetIO().Fonts;
        atlas.Clear();
        addFonts();
        if (!atlas.Build()) throw new InvalidOperationException("Font atlas could not be built.");
        atlas.SetTexID(new IntPtr(1));
    }

    public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => new(2);
    public void DestroyTexture(IntPtr texture) { }
    public void Close() { }
}
