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
        try
        {
            var io = ImGui.GetIO();
            io.DisplaySize = new Vector2(1920, 1080);
            io.DeltaTime = 1f / 60;
            var frame = menu.Attach(new PackageFrame());
            for (var i = 0; i < 3; i++)
            {
                ImGui.NewFrame();
                frame.Draw();
                ImGui.Render();
            }
            return menu.Error is null && ImGui.GetDrawData().TotalVtxCount > 0 ? 0 : 1;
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
    }

    public bool RebuildFonts(Action addFonts)
    {
        var atlas = ImGui.GetIO().Fonts;
        atlas.Clear();
        addFonts();
        if (!atlas.Build()) throw new InvalidOperationException("Font build failed.");
        atlas.SetTexID(new IntPtr(1));
        return true;
    }

    public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => new(2);
    public void DestroyTexture(IntPtr texture) { }
    public void Close() { }
}
