using System.Numerics;
using ImGuiNET;
using Laniakea.Builtin;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>Custom controls through the public layer.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class ControlLayerTests : IDisposable
{
    private readonly IntPtr _context;

    public ControlLayerTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        ImGui.GetIO().DeltaTime = 1f / 60f;
    }

    public void Dispose() => ImGui.DestroyContext(_context);

    private sealed class WithWheel
    {
        [ColorWheel] public Vector4 Tint = new(2, -1, 0.5f, 1);
    }

    [Fact]
    public void A_one_line_attribute_makes_a_row_and_its_Sanitize_runs_on_load()
    {
        var settings = new WithWheel();
        var setup = MenuSetup.Build(settings, new LaniakeaOptions());
        var row = setup.Model.AllRows.Single(r => r.Member?.Name == "Tint");
        Assert.IsType<ColorWheelControl>(row.Control);
        row.Control.Load(row.Member, System.Text.Json.Nodes.JsonNode.Parse("{\"X\":5,\"Y\":-3,\"Z\":0.5,\"W\":1}"));
        Assert.Equal(new Vector4(1, 0, 0.5f, 1), settings.Tint);
    }

    private sealed class WrongType
    {
        [ColorWheel] public float Tint;
    }

    [Fact]
    public void A_one_line_attribute_on_the_wrong_type_is_refused() =>
        Assert.Throws<InvalidOperationException>(() => MenuSetup.Build(new WrongType(), new LaniakeaOptions()));

    [Fact]
    public void Anim_eases_toward_its_target()
    {
        Assert.Equal(0f, Anim.Toward("test.a", 0f));
        var first = Anim.Toward("test.a", 1f);
        Assert.InRange(first, 0.1f, 0.5f);
        var value = first;
        for (var i = 0; i < 120; i++) value = Anim.Toward("test.a", 1f);
        Assert.Equal(1f, value);
    }
}
