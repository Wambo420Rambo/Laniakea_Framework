using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ImGuiNET;
using Laniakea.Overlay;
using Laniakea.Rendering;
using SharpGen.Runtime;
using Vortice.D3DCompiler;

namespace Laniakea.Tests;

/// <summary>
/// The overlay's renderer details from the audit (F10): the shipped shader
/// bytecode matches its HLSL, and ImGui draw callbacks (and its "reset render
/// state" marker) run in order instead of being skipped.
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)] // ImGui state is process-wide
[Trait(TestCategories.Name, TestCategories.Windows)]
[Trait(TestCategories.Name, TestCategories.GPU)]
public sealed class Dx11ShaderTests
{
    [Theory]
    [InlineData("vs_4_0")]
    [InlineData("ps_4_0")]
    public void The_shipped_bytecode_is_what_the_HLSL_compiles_to(string profile)
    {
        TestCategories.RequireDx11();
        var (source, shipped) = profile == "vs_4_0"
            ? (Dx11Shaders.VertexSource, Dx11Shaders.VertexBytecode)
            : (Dx11Shaders.PixelSource, Dx11Shaders.PixelBytecode);

        var result = Compiler.Compile(source, "main", "overlay", profile, out var blob, out var errors);
        using (errors)
        using (blob)
        {
            Assert.False(result.Failure, errors?.AsString());
            var compiled = blob!.AsBytes();
            Assert.True(compiled.AsSpan().SequenceEqual(shipped),
                $"The {profile} HLSL changed: put this in Dx11Shaders:\n{Convert.ToBase64String(compiled)}");
        }
    }

    private static int _calls;
    private static Action? _changeOutput;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void ChangeRenderTarget(ImDrawList* list, ImDrawCmd* command)
    {
        _calls++;
        _changeOutput?.Invoke();
    }

    [Fact]
    public unsafe void A_draw_callback_runs_and_reset_render_state_keeps_drawing_correct()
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
            Fonts.UseBuiltIn();

            WarpCanvas canvas;
            try
            {
                canvas = new WarpCanvas(64, 64);
            }
            catch (Exception error) when (error is SharpGenException or COMException or DllNotFoundException)
            {
                Assert.Skip($"WARP/DX11 is unavailable: {error.Message}");
                return;
            }

            using (canvas)
            {
                canvas.RebuildFonts(() => io.Fonts.AddFontDefault());
                canvas.BeforeFrame();
                _calls = 0;
                _changeOutput = canvas.UnbindRenderTarget;

                ImGui.NewFrame();
                var draw = ImGui.GetForegroundDrawList();
                draw.AddCallback((IntPtr)(delegate* unmanaged[Cdecl]<ImDrawList*, ImDrawCmd*, void>)&ChangeRenderTarget, IntPtr.Zero);
                draw.AddCallback(Dx11Renderer.ResetRenderStateCallback, IntPtr.Zero);
                // Drawn after both: a broken state after the callback would lose it.
                draw.AddRectFilled(new Vector2(8, 8), new Vector2(56, 56), 0xFF0000FF); // opaque red (ABGR)
                ImGui.Render();

                var pixels = canvas.Render(new Vector4(0f, 0f, 0f, 1f));

                Assert.Equal(1, _calls);
                var centre = (32 * 64 + 32) * 4;
                Assert.True(pixels[centre] > 200 && pixels[centre + 1] < 50 && pixels[centre + 2] < 50,
                    $"the rectangle after the callbacks wasn't drawn (pixel {pixels[centre]},{pixels[centre + 1]},{pixels[centre + 2]})");
            }
        }
        finally
        {
            _changeOutput = null;
            ImGui.DestroyContext(context);
        }
    }
}
