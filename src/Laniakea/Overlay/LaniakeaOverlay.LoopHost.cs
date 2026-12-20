using ImGuiNET;
using Laniakea.Host;

namespace Laniakea.Overlay;

internal sealed partial class LaniakeaOverlay
{
    /// <summary>Gives <see cref="OverlayLoop"/> the real window, device and ImGui context.</summary>
    private sealed class LoopHost(LaniakeaOverlay overlay) : IOverlayLoopHost
    {
        private readonly GamepadInput _gamepad = new();
        public bool Closing => overlay._closing;

        public void PumpMessages()
        {
            ImGui.SetCurrentContext(overlay._imgui);
            var keyboardNavigation = overlay.Runtime.Context.CaptureKeyboardNavigation();
            var io = ImGui.GetIO();
            io.ConfigFlags = NavigationFlags(io.ConfigFlags, keyboardNavigation);
            overlay._input!.SetKeyboardNavigation(keyboardNavigation, io);
            overlay._window!.SetNativeDialogOpen(PictureDialog.IsOpen);
            overlay._window.RememberForeground();
            overlay._window.PumpMessages();
        }

        public bool RecoverDevice() => overlay.Recover();

        public bool ApplyFonts() => overlay.ApplyFonts();

        public bool Follow() => overlay.Follow();

        public void BeginFrame(float deltaSeconds)
        {
            ImGui.SetCurrentContext(overlay._imgui);
            var dialogOpen = overlay._window!.NativeDialogOpen;
            overlay._window.SetClickable(!dialogOpen && overlay._input!.Update());
            _gamepad.Update(!dialogOpen && overlay.Runtime.MenuVisible && Native.GetForegroundWindow() == overlay._window.Handle);
            ImGui.GetIO().DeltaTime = deltaSeconds;
            ImGui.NewFrame();
        }

        public void RenderFrame()
        {
            overlay.Runtime.Frame(keyboardPolicyCaptured: true);
            ImGui.Render();
        }

        public bool IsFrameEmpty => ImGui.GetDrawData().TotalVtxCount == 0;

        public bool DrawFrame() => overlay.Draw(ImGui.GetDrawData());

        public void Idle() => Thread.Sleep(OverlayLoop.IdleSleepMilliseconds);

        public void RunQueuedWork() => overlay.Runtime.RunQueuedWork();

        // A high-resolution waitable timer sleeps the rest of the frame without spinning.
        // Older Windows falls back to sleeping the whole milliseconds but the last, then
        // yielding until the time is up: Sleep alone overshoots by up to a timer tick.
        public void Wait(double seconds)
        {
            if (Native.Delay(seconds)) return;
            var until = System.Diagnostics.Stopwatch.GetTimestamp() + (long)(seconds * System.Diagnostics.Stopwatch.Frequency);
            var sleep = (int)(seconds * 1000) - 1;
            if (sleep > 0) Thread.Sleep(sleep);
            while (System.Diagnostics.Stopwatch.GetTimestamp() < until) Thread.Yield();
        }
    }
}
