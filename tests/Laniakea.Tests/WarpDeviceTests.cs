using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;
using SharpGen.Runtime;
using Laniakea.Overlay;
using Laniakea.Rendering;
using Vortice.Direct3D;

namespace Laniakea.Tests;

/// <summary>
/// A GPU-less WARP seam: a hidden window, a software D3D11 device, the real
/// renderer and one ImGui frame. This is the GPU-less half of
/// <c>Overlay_renders_one_frame</c>; the real overlay host is tested separately.
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)] // ImGui state is process-wide; this also serializes the WARP test
[Trait(TestCategories.Name, TestCategories.Windows)]
[Trait(TestCategories.Name, TestCategories.GPU)]
public sealed class WarpDeviceTests
{
    [Fact]
    public void A_hardware_device_failure_falls_back_to_warp()
    {
        TestCategories.RequireDx11();
        OverlayWindow window;
        try
        {
            window = new OverlayWindow("laniakea-fallback-test");
        }
        catch (InvalidOperationException error)
        {
            Assert.Skip($"No usable desktop window: {error.Message}");
            return;
        }

        using (window)
        {
            var tried = new List<DriverType>();
            Dx11Device device;
            try
            {
                device = Dx11Device.Create(window.Handle, 64, 64, (handle, width, height, driver) =>
                {
                    tried.Add(driver);
                    if (driver == DriverType.Hardware) throw new COMException("no usable hardware device");
                    return new Dx11Device(handle, width, height, driver);
                });
            }
            catch (Exception error) when (error is SharpGenException or COMException)
            {
                Assert.Skip($"WARP is unavailable too: {error.Message}");
                return;
            }

            using (device)
            {
                Assert.Equal([DriverType.Hardware, DriverType.Warp], tried);
                Assert.Equal(DriverType.Warp, device.Driver);
                Assert.False(device.Lost);
                Assert.NotNull(device.FallbackHResult); // audit B4: the reason the hardware device failed is kept
            }
        }
    }

    [Fact]
    public void The_production_factory_makes_a_hardware_or_warp_device()
    {
        TestCategories.RequireDx11();
        using var window = new OverlayWindow("laniakea-production-device");
        var previous = Dx11Device.Factory;
        try
        {
            using var device = Dx11Device.Factory(window.Handle, 64, 64);
            Assert.True(device.Driver is DriverType.Hardware or DriverType.Warp);
            Assert.False(device.Lost);
        }
        catch (Exception error) when (error is SharpGenException or COMException)
        {
            Assert.Skip($"No DX11 device is available: {error.Message}");
        }
        finally
        {
            Dx11Device.Factory = previous;
        }
    }

    [Fact]
    public void The_WARP_device_creates_a_swap_chain_and_presents_a_frame()
    {
        TestCategories.RequireDx11();

        OverlayWindow window;
        try
        {
            window = new OverlayWindow("laniakea-warp-test");
        }
        catch (InvalidOperationException error)
        {
            Assert.Skip($"No usable desktop window: {error.Message}");
            return;
        }

        using (window)
        {
            Dx11Device device;
            var previousFactory = Dx11Device.Factory;
            try
            {
                // Prove the production seam: LaniakeaOverlay asks this factory for its device.
                Dx11Device.Factory = (handle, width, height) => new Dx11Device(handle, width, height, DriverType.Warp);
                device = Dx11Device.Factory(window.Handle, 64, 64);
            }
            catch (SharpGenException error)
            {
                Dx11Device.Factory = previousFactory;
                Assert.Skip($"WARP/DX11 is unavailable: {error.Message}");
                return;
            }
            finally
            {
                Dx11Device.Factory = previousFactory;
            }

            using (device)
            {
                Assert.False(device.Lost);

                var context = ImGui.CreateContext();
                try
                {
                    ImGui.SetCurrentContext(context);
                    var io = ImGui.GetIO();
                    io.DisplaySize = new Vector2(64, 64);
                    io.DeltaTime = 1f / 60f;
                    unsafe { io.NativePtr->IniFilename = null; }
                    Fonts.UseBuiltIn();

                    using var renderer = new Dx11Renderer(device.Device, device.Context);
                    renderer.UploadFonts();

                    ImGui.NewFrame();
                    ImGui.SetNextWindowPos(Vector2.Zero);
                    ImGui.SetNextWindowSize(new Vector2(64, 64));
                    ImGui.Begin("warp", ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove);
                    ImGui.TextUnformatted("Laniakea WARP");
                    ImGui.End();
                    ImGui.Render();

                    var data = ImGui.GetDrawData();
                    Assert.True(data.TotalVtxCount > 0, "The test frame produced no vertices.");

                    device.Begin();
                    renderer.Render(data, device.BackBuffer);
                    device.Present(vsync: false);
                }
                finally
                {
                    ImGui.DestroyContext(context);
                }
            }
        }
    }

    // The opt-in flip-model swap chain: made through DirectComposition, presents, survives a resize.
    [Fact]
    public void A_flip_model_composition_swap_chain_presents_and_resizes()
    {
        TestCategories.RequireDx11();
        OverlayWindow window;
        try
        {
            window = new OverlayWindow("laniakea-flip-test", composition: true);
        }
        catch (InvalidOperationException error)
        {
            Assert.Skip($"No usable desktop window: {error.Message}");
            return;
        }

        using (window)
        {
            Dx11Device device;
            try
            {
                device = new Dx11Device(window.Handle, 64, 64, DriverType.Warp, flip: true);
            }
            catch (SharpGenException error)
            {
                Assert.Skip($"WARP/DX11 or DirectComposition is unavailable: {error.Message}");
                return;
            }

            using (device)
            {
                Assert.True(device.Flip);
                Assert.Null(device.FallbackHResult); // WARP chosen on purpose: no software-rendering notice (audit B4)
                for (var frame = 0; frame < 3; frame++)
                {
                    device.Begin();
                    device.Present(vsync: false);
                }

                device.Resize(96, 48);
                device.Begin();
                device.Present(vsync: false);
                Assert.False(device.Lost);
            }
        }
    }
}
