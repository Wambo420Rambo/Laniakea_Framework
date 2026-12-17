using ImGuiNET;
using Laniakea;
using Laniakea.Attach.Sample;

// Laniakea UI inside a program that owns its window and its ImGui loop, through menu.Attach.
// The window, input and DX11 renderer below stand for your program's own; the
// Laniakea UI part is Create, Attach, frame.Draw and the ILaniakeaBackend in SampleBackend.cs.

// Settings and configs go to the user's own folder: %LOCALAPPDATA%\LaniakeaAttachSample.
var dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LaniakeaAttachSample");

using var window = new ToolWindow("Laniakea Attach Sample", 1280, 800);
using var device = Dx11Device.Create(window.Handle, window.Width, window.Height);
window.Resized += device.Resize;

var context = ImGui.CreateContext();
ImGui.SetCurrentContext(context);
var io = ImGui.GetIO();
unsafe { io.NativePtr->IniFilename = null; } // no imgui.ini next to the exe
io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;
using var renderer = new Dx11Renderer(device.Device, device.Context);
renderer.UploadFonts(); // ImGui's own font until Laniakea UI's are in

var backend = new SampleBackend(renderer, window);
using var menu = LaniakeaMenu.Create(new Settings(), new LaniakeaOptions
{
    Title = "My Tool",
    AutoSave = true,
    DataDirectory = dataFolder,
    ErrorDialog = ErrorDialog.Always, // with Attach the default shows no message box
});
var frame = menu.Attach(backend); // on this thread: reads the settings, asks for the fonts

// Your own work on another thread: menu.Set is safe from any thread.
using var stop = new CancellationTokenSource();
var worker = Task.Run(async () =>
{
    while (!stop.IsCancellationRequested)
    {
        await Task.Delay(100).ConfigureAwait(false);
        if (menu.Settings.Counting) menu.Set(s => s.TickCount++);
    }
});

var clock = System.Diagnostics.Stopwatch.StartNew();
while (window.IsOpen && frame.IsRunning)
{
    window.PumpMessages();
    if (!window.IsOpen) break;

    backend.ApplyFonts();
    io.DisplaySize = new(window.Width, window.Height);
    io.DeltaTime = Math.Max(1e-4f, (float)clock.Elapsed.TotalSeconds);
    clock.Restart();

    ImGui.NewFrame();
    try
    {
        frame.Draw(); // Laniakea UI: the menu, notifications, panels and OnDraw
        ImGui.Render();
        if (window.IsOpen)
        {
            device.Begin(menu.Settings.Background);
            renderer.Render(ImGui.GetDrawData());
            device.Present(vsync: true);
        }
    }
    finally
    {
        frame.CompleteFrame(); // draw data has been submitted, or is abandoned on exit
    }
}

stop.Cancel();
worker.Wait();
// Still on the drawing thread: Dispose closes Laniakea UI at once (the window's X), saves, runs OnClose.
// From a worker thread, request Stop and keep the host drawing until Closed completes.
menu.Dispose();
ImGui.DestroyContext(context);
