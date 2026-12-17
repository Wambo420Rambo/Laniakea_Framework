using ImGuiNET;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class FontAtlasIsolationTests
{
    [Fact]
    public unsafe void Built_in_test_fonts_do_not_keep_large_fonts_from_a_destroyed_atlas()
    {
        var state = new LaniakeaContext();
        state.MakeCurrent();
        try
        {
            var first = ImGui.CreateContext();
            try
            {
                ImGui.SetCurrentContext(first);
                Fonts.UseBuiltIn();
                state.Fonts.BodyLarge = ImGui.GetIO().Fonts.AddFontDefault();
                state.Fonts.CaptionLarge = ImGui.GetIO().Fonts.AddFontDefault();
                Assert.True(state.Fonts.BodyLarge.NativePtr != null);
                Assert.True(state.Fonts.CaptionLarge.NativePtr != null);
            }
            finally
            {
                ImGui.DestroyContext(first);
            }

            var second = ImGui.CreateContext();
            try
            {
                ImGui.SetCurrentContext(second);
                Fonts.UseBuiltIn();
                // Inspect fields before passing anything to native font measurement.
                Assert.True(state.Fonts.BodyLarge.NativePtr == null);
                Assert.True(state.Fonts.CaptionLarge.NativePtr == null);
                Assert.True(Fonts.For(TextStyle.Body, 60f).NativePtr == Fonts.Get(TextStyle.Body).NativePtr);
                Assert.True(Fonts.For(TextStyle.Caption, 60f).NativePtr == Fonts.Get(TextStyle.Caption).NativePtr);
            }
            finally
            {
                ImGui.DestroyContext(second);
            }
        }
        finally
        {
            state.ReleaseCurrent();
        }
    }
}
