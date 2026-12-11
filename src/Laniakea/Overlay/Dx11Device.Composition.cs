using SharpGen.Runtime;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace Laniakea.Overlay;

// The flip-model path (F10): a composition swap chain that DirectComposition puts on
// the window. A plain window swap chain in flip mode can't be see-through (it showed a
// black background), a composition one can: its alpha is premultiplied, and what ImGui
// blends onto the cleared, fully transparent buffer already is.
internal sealed partial class Dx11Device
{
    private sealed class Composition(IDCompositionDevice device, IDCompositionTarget target, IDCompositionVisual visual) : IDisposable
    {
        public void Dispose()
        {
            visual.Dispose();
            target.Dispose();
            device.Dispose();
        }
    }

    private (IDXGISwapChain, Composition) CreateComposition(IDXGIDevice dxgiDevice, IDXGIFactory factory, IntPtr window, int width, int height)
    {
        using var factory2 = factory.QueryInterface<IDXGIFactory2>();
        var swapChain = factory2.CreateSwapChainForComposition(Device, new SwapChainDescription1
        {
            Width = Math.Max(1, width),
            Height = Math.Max(1, height),
            Format = BufferFormat,
            SampleDescription = new SampleDescription(1, 0),
            BufferUsage = Usage.RenderTargetOutput,
            BufferCount = 2,
            Scaling = Scaling.Stretch,
            SwapEffect = SwapEffect.FlipSequential,
            AlphaMode = AlphaMode.Premultiplied,
        }, null);
        IDCompositionDevice? device = null;
        IDCompositionTarget? target = null;
        IDCompositionVisual? visual = null;
        try
        {
            device = DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgiDevice);
            device.CreateTargetForHwnd(window, true, out target).CheckError();
            device.CreateVisual(out visual).CheckError();
            visual!.SetContent(swapChain).CheckError();
            target!.SetRoot(visual).CheckError();
            device.Commit().CheckError();
            return (swapChain, new Composition(device, target, visual));
        }
        catch
        {
            visual?.Dispose();
            target?.Dispose();
            device?.Dispose();
            swapChain.Dispose();
            throw;
        }
    }
}
