using System.Collections.Concurrent;
using ImGuiNET;
using Laniakea.Builtin;
using Laniakea.Host;
using Laniakea.Persistence;

namespace Laniakea.Overlay;

/// <summary>
/// Laniakea UI's own backend: a click-through DX11 overlay window over the main
/// screen, or over the target game (following it as it moves). It
/// runs ImGui and hands each frame to <see cref="MenuRuntime"/>. When there is
/// nothing to draw it stops presenting and only checks keys about 60 times a
/// second, so a hidden menu costs next to nothing.
/// </summary>
internal sealed partial class LaniakeaOverlay : ILaniakeaBackend, IDisposable
{
    private readonly LaniakeaOptions _options;
    private OverlayWindow? _window;
    private Dx11Device? _device;
    private Dx11Renderer? _renderer;
    private InputHandler? _input;
    private IntPtr _imgui;
    private Action? _pendingFonts;
    private volatile bool _closing;

    public LaniakeaOverlay(MenuSetup setup, LaniakeaOptions options, SettingsFile file, ConcurrentQueue<Action>? posted = null)
    {
        _options = options;
        Runtime = new MenuRuntime(setup, options, file, this, posted);
    }

    public MenuRuntime Runtime { get; }

    internal static ImGuiConfigFlags NavigationFlags(ImGuiConfigFlags flags, bool keyboardNavigation) =>
        (flags & ~ImGuiConfigFlags.NavEnableKeyboard) | ImGuiConfigFlags.NavEnableGamepad |
        (keyboardNavigation ? ImGuiConfigFlags.NavEnableKeyboard : ImGuiConfigFlags.None);

    /// <summary>Opens the window and runs frames on this thread until the overlay is closed.</summary>
    public void Run()
    {
        var previousDpi = Native.UsePerMonitorDpi();
        try { RunOnRenderThread(); }
        finally
        {
            if (previousDpi != IntPtr.Zero) Native.SetThreadDpiAwarenessContext(previousDpi);
        }
    }

    private void RunOnRenderThread()
    {
        _window = new OverlayWindow(_options.Title, _options.EffectiveIdentity.WindowClassPrefix, _options.ShowInTaskbar, _options.FlipModelSwapChain);
        _window.Destroyed += () => _closing = true;
        _window.Faulted = error => Faults.Report(Runtime.Context.Faults, "Overlay window", error);
        _device = MakeDevice();
        _window.Resized += ResizeDevice; // the device can be remade (Recover), so not _device.Resize itself
        _window.Resized += (width, height) => ImGui.GetIO().DisplaySize = new(width, height);

        _imgui = ImGui.CreateContext();
        ImGui.SetCurrentContext(_imgui);
        var io = ImGui.GetIO();
        unsafe { io.NativePtr->IniFilename = null; } // only our own context; the Attach host owns its own layout
        io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;
        var keyboardNavigation = Runtime.Context.CaptureKeyboardNavigation();
        io.ConfigFlags = NavigationFlags(io.ConfigFlags, keyboardNavigation);
        io.DisplaySize = new(_window.Width, _window.Height);
        _renderer = new Dx11Renderer(_device.Device, _device.Context);
        _input = new InputHandler(_window.Handle, keyboardNavigation);
        _window.Input = _input;
        Runtime.Context.Dialog.Opening = () => _window?.SetNativeDialogOpen(true);

        try
        {
            Runtime.Start();
            Runtime.WatchFullscreen(Host.FullscreenWatch.WindowsSaysFullscreen);
            _window.Following = Runtime.Target is not null;
            // StartHidden must never take the keyboard, with or without a target.
            // Only a menu that starts open may activate the overlay.
            ShowOverlayWindow(_window, activate: Runtime.MenuVisible, _options.ExcludeFromCapture);
            Runtime.VisibilityChanged += visible =>
            {
                if (!visible) _window?.RestoreFocus(); // closing the menu gives the keyboard back, also without a target
            };
            Follow();
            new OverlayLoop(new LoopHost(this), new StopwatchClock(), _options.MaxFrameRate).Run();
        }
        finally
        {
            Runtime.Context.Dialog.Opening = null;
            Runtime.Shutdown(); // drop our cache and free its pictures before disposing the device
        }
    }

    /// <summary>
    /// The production order: show the window first, then hide it from screen
    /// capture. Windows only accepts the capture flag on a visible window.
    /// Shared with the real Windows test so it proves this exact order.
    /// </summary>
    internal static bool ShowOverlayWindow(OverlayWindow window, bool activate, bool excludeFromCapture)
    {
        window.Show(activate);
        var excluded = !excludeFromCapture || CaptureExclusion.Apply(window.Handle);
        if (!excluded)
            Notifications.Show("Couldn't hide the overlay from screen capture (needs Windows 10 2004 or later).", NoticeKind.Error);
        return excluded;
    }

    // Sits the window on the target's picture; false while there is none (minimized, not running).
    private bool Follow()
    {
        if (Runtime.Target is not { } target) return true;
        if (target.Standby)
        {
            _window!.Place(_window.Screen); // a bridged game with no window (yet): the whole screen, as without a target
            Runtime.Origin = new(_window.Screen.X, _window.Screen.Y);
            return true;
        }

        if (!target.Showing)
        {
            _window!.Hide();
            return false;
        }

        _window!.Following = true;
        _window.Place(target.Area);
        Runtime.Origin = new(target.Area.X, target.Area.Y);
        return true;
    }

    private unsafe bool ApplyFonts()
    {
        if (_pendingFonts is not { } addFonts) return true;
        _pendingFonts = null;
        var io = ImGui.GetIO();
        io.Fonts.Clear();
        io.NativePtr->FontDefault = null;
        addFonts();
        try
        {
            _renderer!.UploadFonts();
            return true;
        }
        catch (SharpGen.Runtime.SharpGenException error) when (_device!.Lost)
        {
            _deviceFailure = error;
            return false; // no ImGui frame until the replacement atlas reaches the replacement device
        }
    }

    public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => _renderer!.CreateTexture(rgba, width, height);

    public void DestroyTexture(IntPtr texture) => _renderer?.DestroyTexture(texture);

    public bool RebuildFonts(Action addFonts)
    {
        if (_pendingFonts is not null) return false;
        _pendingFonts = addFonts;
        return true;
    }

    /// <summary>The scaling of the monitor the overlay is on (1 at 100 %), from Windows.</summary>
    public float DpiScale => _window is { Handle: var handle } && handle != IntPtr.Zero && Native.GetDpiForWindow(handle) is var dpi and > 0
        ? dpi / 96f
        : 1f;

    /// <summary>Ends the loop after this frame; <see cref="Run"/> then frees everything and returns.</summary>
    void ILaniakeaBackend.Close()
    {
        _closing = true;
        Runtime.StopDrawing();
    }

    public void Dispose()
    {
        _closing = true;
        if (_window is { } window) window.Input = null;
        try
        {
            try { DisposeGraphics(); }
            finally
            {
                var imgui = _imgui;
                _imgui = IntPtr.Zero;
                if (imgui != IntPtr.Zero) ImGui.DestroyContext(imgui);
            }
        }
        finally
        {
            var windowToDestroy = _window;
            _window = null;
            windowToDestroy?.Dispose();
        }
    }
}
