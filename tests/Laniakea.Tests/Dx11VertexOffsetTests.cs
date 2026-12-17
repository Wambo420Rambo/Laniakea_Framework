using System.Numerics;
using ImGuiNET;

namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
[Trait(TestCategories.Name, TestCategories.Windows)]
[Trait(TestCategories.Name, TestCategories.GPU)]
public sealed class Dx11VertexOffsetTests
{
    [Fact]
    public unsafe void Dx11_draws_the_marker_after_crossing_the_16_bit_vertex_boundary()
    {
        TestCategories.RequireDx11();
        var context = ImGui.CreateContext();
        try
        {
            ImGui.SetCurrentContext(context);
            var io = ImGui.GetIO();
            io.DisplaySize = new Vector2(64, 64);
            io.DeltaTime = 1f / 60f;
            io.NativePtr->IniFilename = null;
            // Match the standalone renderer: ImGui can split a single large
            // list into commands with a nonzero base vertex for 16-bit indices.
            io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;
            using var canvas = new WarpCanvas(64, 64);
            canvas.RebuildFonts(() => io.Fonts.AddFontDefault());
            canvas.BeforeFrame();

            ImGui.NewFrame();
            var draw = ImGui.GetForegroundDrawList();
            for (var i = 0; i < 17_000; i++)
                draw.AddRectFilled(new Vector2(1, 1), new Vector2(2, 2), 0xFF00FF00u);

            const uint red = 0xFF0000FFu; // opaque red in ImGui's ABGR packing
            draw.AddRectFilled(new Vector2(24, 24), new Vector2(40, 40), red);
            ImGui.Render();

            var rendered = ImGui.GetDrawData();
            Assert.True(rendered.TotalVtxCount > ushort.MaxValue);
            Assert.True(draw.VtxBuffer.Size > ushort.MaxValue);
            Assert.True(draw.CmdBuffer.Size >= 2);
            var markerCommand = draw.CmdBuffer[draw.CmdBuffer.Size - 1];
            Assert.True(markerCommand.VtxOffset > 0);
            Assert.True(markerCommand.ElemCount >= 6);
            Assert.Equal(red, draw.VtxBuffer[draw.VtxBuffer.Size - 1].col);

            var pixels = canvas.Render(new Vector4(0f, 0f, 0f, 1f));
            var center = (32 * 64 + 32) * 4;
            Assert.Equal(new byte[] { 255, 0, 0, 255 }, pixels.AsSpan(center, 4).ToArray());
        }
        finally
        {
            ImGui.DestroyContext(context);
        }
    }
}
