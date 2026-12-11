// Adapted from ClickableTransparentOverlay (https://github.com/zaafar/ClickableTransparentOverlay),
// Copyright (c) zaafar, Apache License 2.0. See THIRD-PARTY-NOTICES.md.
using System.Runtime.InteropServices;
using SharpGen.Runtime;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Laniakea.Overlay;

/// <summary>The DX11 device and the overlay window's swap chain.</summary>
internal sealed class Dx11Device : IDisposable
{
    private const Format BufferFormat = Format.R8G8B8A8_UNorm;
    private readonly IDXGISwapChain _swapChain;
    private ID3D11RenderTargetView? _target;

    /// <summary>How Laniakea UI makes a device. Tests point it at WARP (or a failing factory); production uses <see cref="Create"/>.</summary>
    internal static Func<IntPtr, int, int, Dx11Device> Factory { get; set; } =
        static (window, width, height) => Create(window, width, height);

    /// <summary>
    /// Makes the real device: hardware first, then WARP when the machine has no
    /// usable GPU (a VM, Remote Desktop, a driver that failed to start).
    /// </summary>
    internal static Dx11Device Create(IntPtr window, int width, int height) =>
        Create(window, width, height, static (handle, w, h, driver) => new Dx11Device(handle, w, h, driver));

    /// <summary>Like <see cref="Create(IntPtr, int, int)"/>, with a flip-model swap chain when <paramref name="flip"/> is true.</summary>
    internal static Dx11Device Create(IntPtr window, int width, int height, bool flip) =>
        Create(window, width, height, (handle, w, h, driver) => new Dx11Device(handle, w, h, driver, flip));

    /// <summary>The fallback, with a replaceable maker so a test can fail hardware without a broken GPU.</summary>
    internal static Dx11Device Create(IntPtr window, int width, int height,
        Func<IntPtr, int, int, DriverType, Dx11Device> make)
    {
        try
        {
            return make(window, width, height, DriverType.Hardware);
        }
        catch (Exception error) when (error is SharpGenException or COMException)
        {
            return make(window, width, height, DriverType.Warp);
        }
    }

    public Dx11Device(IntPtr window, int width, int height) : this(window, width, height, DriverType.Hardware)
    {
    }

    /// <param name="driverType">The D3D11 driver to use: hardware in production, WARP for headless/GPU-less tests.</param>
    /// <param name="flip">
    /// True: a flip-model swap chain (two buffers, FlipDiscard; less copying and latency in the
    /// compositor, F10). False: the classic one-buffer Discard swap chain.
    /// </param>
    public Dx11Device(IntPtr window, int width, int height, DriverType driverType, bool flip = false)
    {
        Flip = flip;
        Driver = driverType;
        D3D11.D3D11CreateDevice(null, driverType, DeviceCreationFlags.None,
            [FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0],
            out ID3D11Device device, out ID3D11DeviceContext context).CheckError();
        Device = device;
        Context = context;

        using var dxgiDevice = Device.QueryInterface<IDXGIDevice>();
        using var adapter = dxgiDevice.GetParent<IDXGIAdapter>();
        using var factory = adapter.GetParent<IDXGIFactory>();
        _swapChain = flip ? CreateFlip(factory, window, width, height) : factory.CreateSwapChain(Device, new SwapChainDescription
        {
            BufferCount = 1,
            BufferDescription = new ModeDescription(width, height, BufferFormat),
            Windowed = true,
            OutputWindow = window,
            SampleDescription = new SampleDescription(1, 0),
            SwapEffect = SwapEffect.Discard,
            BufferUsage = Usage.RenderTargetOutput,
        });
        factory.MakeWindowAssociation(window, WindowAssociationFlags.IgnoreAll);
        CreateTarget();
    }

    public ID3D11Device Device { get; }

    /// <summary>True when the swap chain is flip-model (<see cref="LaniakeaOptions.FlipModelSwapChain"/>).</summary>
    public bool Flip { get; }

    // A window swap chain may not ask for premultiplied alpha; the see-through comes from the
    // window's DWM glass (DwmExtendFrameIntoClientArea), as with the classic swap chain.
    private IDXGISwapChain CreateFlip(IDXGIFactory factory, IntPtr window, int width, int height)
    {
        using var factory2 = factory.QueryInterface<IDXGIFactory2>();
        return factory2.CreateSwapChainForHwnd(Device, window, new SwapChainDescription1
        {
            Width = width,
            Height = height,
            Format = BufferFormat,
            SampleDescription = new SampleDescription(1, 0),
            BufferUsage = Usage.RenderTargetOutput,
            BufferCount = 2,
            Scaling = Scaling.Stretch,
            SwapEffect = SwapEffect.FlipDiscard,
            AlphaMode = AlphaMode.Unspecified,
        });
    }

    /// <summary>The driver this device was made with (hardware, or WARP after the fallback).</summary>
    public DriverType Driver { get; }

    /// <summary>True once the GPU dropped the device (driver update or reset, GPU hang): it must be remade.</summary>
    public bool Lost => Device.DeviceRemovedReason.Failure;
    public ID3D11DeviceContext Context { get; }

    /// <summary>Matches the back buffer to the window's new size.</summary>
    public void Resize(int width, int height)
    {
        if (width <= 0 || height <= 0) return;
        Context.UnsetRenderTargets();
        _target?.Dispose();
        _target = null;
        _swapChain.ResizeBuffers(0, width, height, BufferFormat, SwapChainFlags.None).CheckError(); // 0: keep the buffer count
        CreateTarget();
    }

    /// <summary>Binds the back buffer and clears it to fully see-through.</summary>
    /// <remarks>Binds every frame: with a flip-model chain the back buffer rotates after each Present.</remarks>
    public void Begin()
    {
        Context.OMSetRenderTargets(_target!);
        Context.ClearRenderTargetView(_target!, new Color4(0f, 0f, 0f, 0f));
    }

    /// <summary>Shows the frame. With <paramref name="vsync"/> it waits for the screen's refresh.</summary>
    public void Present(bool vsync) => _swapChain.Present(vsync ? 1 : 0, PresentFlags.None).CheckError();

    private void CreateTarget()
    {
        using var backBuffer = _swapChain.GetBuffer<ID3D11Texture2D>(0);
        _target = Device.CreateRenderTargetView(backBuffer);
    }

    public void Dispose()
    {
        _target?.Dispose();
        _swapChain.Dispose();
        Context.ClearState();
        Context.Flush();
        Context.Dispose();
        Device.Dispose();
    }
}
