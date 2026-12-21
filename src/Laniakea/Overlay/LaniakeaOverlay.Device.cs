using ImGuiNET;
using SharpGen.Runtime;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea.Overlay;

// Drawing a frame, and coming back after the GPU drops the device (driver update or reset, GPU hang).
internal sealed partial class LaniakeaOverlay
{
    private const int MaxRecoveriesInARow = 3;
    private Exception? _deviceFailure;
    private readonly GraphicsRecovery _recovery = new(MaxRecoveriesInARow);

    // Draws and presents; true if the frame reached the screen.
    private bool Draw(ImDrawDataPtr data)
    {
        try
        {
            _device!.Begin();
            _renderer!.Render(data, _device.BackBuffer);
            _device.Present(vsync: true);
            _recovery.Presented();
            return true;
        }
        catch (SharpGenException error) when (_device!.Lost)
        {
            _deviceFailure = error; // remade before the next frame
            return false;
        }
    }

    private void ResizeDevice(int width, int height)
    {
        if (_deviceFailure is not null) return; // the replacement uses the latest window size
        try
        {
            _device?.Resize(width, height);
        }
        catch (Exception error) when (_device is not null)
        {
            // A lost device, or a resize that failed another way: either way the device is remade
            // before the next frame. Only the unexpected kind is worth an error report.
            _deviceFailure = error;
            if (error is not OutOfMemoryException && (error is not SharpGenException || !_device.Lost))
                Faults.Report(Runtime.Context.Faults, "Overlay resize", error);
        }
    }

    // The factory (tests swap it), unless the app asked for the flip-model swap chain.
    // A fallback from a failed GPU to software rendering is said once per app.
    private Dx11Device MakeDevice()
    {
        var device = _options.FlipModelSwapChain
            ? Dx11Device.Create(_window!.Handle, _window.Width, _window.Height, flip: true)
            : Dx11Device.Factory(_window!.Handle, _window.Width, _window.Height);
        if (device.FallbackHResult is { } failure) SoftwareRendering.Report(Runtime.Context.Faults, failure);
        return device;
    }

    // A new device and renderer for the same window. Pictures load again on their next use; the fonts are rebuilt.
    private bool Recover()
    {
        if (_deviceFailure is not { } failure) return true;
        // Handle the original Win32 callback error here. A removed/reset
        // replacement can retry next loop, with no frame on partial graphics.
        var rebuilt = _recovery.TryRebuild(failure, () =>
        {
            Runtime.Context.MakeCurrent();
            Textures.ReleaseAll();
            DisposeGraphics();
        }, () =>
        {
            _device = MakeDevice();
            _renderer = new Dx11Renderer(_device.Device, _device.Context);
        }, out var retry);
        _deviceFailure = retry;
        if (!rebuilt) return false;

        Textures.Attach(this);
        Runtime.ReloadFonts();
        Notifications.Show("The overlay graphics were reinitialized.", NoticeKind.Info);
        return true;
    }

    private void DisposeGraphics()
    {
        var renderer = _renderer;
        var device = _device;
        _renderer = null;
        _device = null;
        try { renderer?.Dispose(); }
        finally { device?.Dispose(); }
    }
}
