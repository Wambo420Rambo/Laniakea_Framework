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
internal sealed partial class Dx11Device : IDisposable
{
    private const Format BufferFormat = Format.R8G8B8A8_UNorm;
    private readonly IDXGISwapChain _swapChain;
    private readonly Composition? _composition; // set with a flip-model composition swap chain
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

    /// <summary>Like <see cref="Create(IntPtr, int, int)"/>; <paramref name="flip"/> asks for a flip-model composition swap chain.</summary>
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
            var device = make(window, width, height, DriverType.Warp);
            device.FallbackHResult = error.HResult;
            return device;
        }
    }

    /// <summary>
    /// Set only when <see cref="Create(IntPtr, int, int, Func{IntPtr, int, int, DriverType, Dx11Device})"/> fell
    /// back to WARP because the hardware device failed: that failure's HRESULT. Null for a device made as WARP on purpose.
    /// </summary>
    internal int? FallbackHResult { get; private set; }

    public Dx11Device(IntPtr window, int width, int height) : this(window, width, height, DriverType.Hardware)
    {
    }

    /// <param name="driverType">The D3D11 driver to use: hardware in production, WARP for headless/GPU-less tests.</param>
    /// <param name="flip">
    /// True: a flip-model swap chain shown through DirectComposition (premultiplied alpha,
    /// see <see cref="LaniakeaOptions.FlipModelSwapChain"/>). The window must have been made
    /// with WS_EX_NOREDIRECTIONBITMAP. False: the classic one-buffer Discard swap chain.
    /// </param>
    public Dx11Device(IntPtr window, int width, int height, DriverType driverType, bool flip = false)
    {
        Driver = driverType;
        using var construction = new DeviceConstruction();
        var result = D3D11.D3D11CreateDevice(null, driverType, DeviceCreationFlags.None,
            [FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0],
            out ID3D11Device device, out ID3D11DeviceContext context);
        if (device is not null) construction.Own(device);
        if (context is not null) construction.Own(context);
        result.CheckError();
        Device = device!;
        Context = context!;

        using var dxgiDevice = Device.QueryInterface<IDXGIDevice>();
        using var adapter = dxgiDevice.GetParent<IDXGIAdapter>();
        using var factory = adapter.GetParent<IDXGIFactory>();
        if (flip)
        {
            (_swapChain, _composition) = CreateComposition(dxgiDevice, factory, window, width, height);
            construction.Own(_swapChain);
            construction.Own(_composition);
            CreateTarget();
            construction.Complete();
            return;
        }

        _swapChain = factory.CreateSwapChain(Device, new SwapChainDescription
        {
            BufferCount = 1,
            BufferDescription = new ModeDescription(width, height, BufferFormat),
            Windowed = true,
            OutputWindow = window,
            SampleDescription = new SampleDescription(1, 0),
            SwapEffect = SwapEffect.Discard,
            BufferUsage = Usage.RenderTargetOutput,
        });
        construction.Own(_swapChain);
        factory.MakeWindowAssociation(window, WindowAssociationFlags.IgnoreAll);
        CreateTarget();
        construction.Complete();
    }

    public ID3D11Device Device { get; }

    /// <summary>True with a flip-model composition swap chain.</summary>
    public bool Flip => _composition is not null;

    /// <summary>The driver this device was made with (hardware, or WARP after the fallback).</summary>
    public DriverType Driver { get; }

    /// <summary>True once the GPU dropped the device (driver update or reset, GPU hang): it must be remade.</summary>
    public bool Lost => Device.DeviceRemovedReason.Failure;
    public ID3D11DeviceContext Context { get; }
    internal ID3D11RenderTargetView? BackBuffer => _target;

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
        _composition?.Dispose();
        _swapChain.Dispose();
        Context.ClearState();
        Context.Flush();
        Context.Dispose();
        Device.Dispose();
    }
}
