---
title: How rendering works
description: The overlay frame loop, the order of work in each Laniakea UI frame, the Painter API, OnDraw, and hosting Laniakea UI in your own ImGui program.
---

# How rendering works

## The overlay loop

`OverlayLoop.Run` (`src/Laniakea/Overlay/OverlayLoop.cs`) repeats:

```mermaid
flowchart TB
    subgraph prep["Before the frame"]
        direction LR
        A["1 · Read input<br/>window messages, keys, mouse"] --> B["2 · Follow the game<br/>place the overlay"] --> C["3 · Recover the device<br/>rebuild a lost DX11 device"] --> D["4 · Apply fonts"]
    end
    subgraph frame["The frame"]
        direction LR
        E["5 · Begin the frame<br/>delta, input, NewFrame"] --> F["6 · Draw<br/>OnDraw, panels, menu"] --> G{"game<br/>visible?"}
        G -- no --> I["Idle 15 ms"]
        G -- yes --> H{"drawn nothing<br/>twice?"}
        H -- no --> P["7 · Present<br/>via DX11"]
        H -- yes --> I
    end
    prep --> frame

    classDef step fill:#2a2450,stroke:#8f7dff,color:#f1f0ff
    classDef draw fill:#3a1c2e,stroke:#ff7eb6,color:#ffe9f3
    classDef check fill:#3a3418,stroke:#ffcb6b,color:#fff6d8
    classDef out fill:#173a33,stroke:#4fd6a4,color:#e9fff8
    class A,B,C,D,E step
    class F draw
    class G,H check
    class P,I out
```

After step 7 (or the idle wait) the loop starts again at step 1.

- While the target window is minimised or missing, frames still run (keys and
  posted work keep working) but nothing is presented.
- An empty frame is presented once, not again and again.
- A lost DX11 device is recreated; without a GPU, WARP is used.
- The frame goes to the window through a classic one-buffer swap chain, or,
  with `FlipModelSwapChain`, through a flip-model swap chain that
  DirectComposition shows on the window (premultiplied alpha).
- The two shaders ship precompiled: nothing is compiled when the overlay starts.
- ImGui draw callbacks (`ImDrawList.AddCallback`) and ImGui's reset-render-state
  marker run in order, between the draws around them.

## Inside one Laniakea UI frame

`MenuRuntime.Frame` (`src/Laniakea/Host/MenuRuntime.cs`) does this, in order:

| # | Step | Notes |
|---|---|---|
| 1 | Panic key | Closes at once; works even while hidden or capturing. |
| 2 | Target and menu key | Shows or hides the menu unless a key capture or text box is active. |
| 3 | Mouse, posted work, `Frame` event | `menu.Set` calls from other threads are applied here, up to about 4 ms a frame; the rest waits for the next frame. |
| 4 | Save tick, list rows, binds, hotkeys, config keys | |
| 5 | Theme, fonts, tooltips, textures | Applied before any drawing. |
| 6 | `OnDraw` | Into the **background** draw list, in screen pixels. |
| 7 | Watermark, panels | Panels share one popup and text focus with the menu. |
| 8 | Menu window | Sidebar, top bar, pages, cards, rows: each row calls its control's `Draw`. |
| 9 | Notifications | On top. |
| 10 | Report edits, undo/reset, snapshot | Raises `Changed`, records undo, refreshes `Snapshot()`. |

An exception anywhere in steps 6–9 from your code is logged, shown as a red
notification and survived. An error inside Laniakea UI's own frame closes the
backend and is reported by `Run`.

## Painter

The full list of `Painter` methods is on [Extension API](../custom-components/extension-api.mdx).

`Painter` (namespace `Laniakea.Rendering`) is a small struct over an ImGui draw
list. Coordinates are screen pixels; colours are `Vector4` RGBA in 0..1.

| Group | Members |
|---|---|
| Shapes | `Fill`, `Border`, `GradientFill`, `Line`, `Circle`, `CircleFill`, `Ellipse`, `EllipseFill`, `Arc`, `Capsule`, `Diamond`, `Chevron` |
| Polygons | `Polyline`, `PolygonFill`, `ConvexFill` |
| Text | `Text(TextStyle, Rect, text, colour, Align)`, `TextAt`, `Measure`, `MeasureAt` |
| Images | `Image`, `Icon(Icon, ...)`, `Icon(string name, ...)` |
| Clipping | `PushClip`, `PopClip` |
| Helpers | `Faded(opacity)`, `WithAlpha`, `ScreenSize` |

Inside a control, use `context.Painter` and `context.Theme`:

```csharp
var t = context.Theme;
context.Painter.Fill(context.Bounds, t.Surface3, t.FrameRadius);
context.Painter.Text(TextStyle.Body, context.Bounds, "Hello", t.Ink, Align.Center);
```

## Drawing over the game: `OnDraw`

```csharp
var options = new LaniakeaOptions
{
    OnDraw = draw =>
    {
        draw.Dot(draw.Screen / 2, 3, new Vector4(1, 1, 1, 1));       // crosshair
        draw.Picture("logo.gif", new Rect(20, 60, 64, 64));
        using (draw.Clip(new Rect(20, 60, 200, 100)))
            draw.Text(new Vector2(24, 64), "clipped", new Vector4(1, 1, 1, 1), 14);
    },
};
```

`OnDraw` runs every frame, menu open or closed. `draw.Target` is the game's
picture (its window without the title bar) when `LaniakeaOptions.Target` is set,
otherwise the whole overlay: `draw.Dot(draw.Target.Center, 3, colour)` marks
the middle of the game.

### `DrawContext`

`public readonly struct DrawContext` · `src/Laniakea/Drawing/DrawContext.cs`

| Member | Meaning |
|---|---|
| `Painter` | Every drawing call: fills, borders, arcs, gradients, icons, images. See [`Painter`](../custom-components/extension-api.mdx#painter). |
| `Theme` | The menu's theme, for matching colours. |
| `Screen` | `Vector2`: the overlay's size in pixels. |
| `Target` | `Rect`: the game's picture when `LaniakeaOptions.Target` is set, otherwise the whole overlay. |
| `Picture(path, area, radius = 0, opacity = 1)` | A PNG, JPG, BMP or GIF (which plays) stretched over `area`. Nothing until it has loaded. Local files only. |
| `Text(position, text, colour, size = 0, align = Left)` | Text with a dark outline, readable on any background. `size` 0 is the theme's body size. Not translated by `Translate`. |
| `Line(from, to, colour, thickness = 1)` | A straight line. |
| `Circle(centre, radius, colour, thickness = 1)` | A circle outline. |
| `Dot(centre, radius, colour)` | A filled circle. |
| `Box(area, colour, radius = 0)` | A filled rectangle. |
| `Frame(area, colour, radius = 0, thickness = 1)` | A rectangle outline. |
| `Polygon(points, colour)` | A filled shape through `points`, concave too. |
| `Lines(points, colour, thickness = 1, closed = false)` | Lines through `points`; `closed` joins the last to the first. |
| `Clip(area)` | Draws only inside `area` until the returned scope is disposed: `using (draw.Clip(r)) { … }`. |

## Theme

Every colour and size comes from the current `Theme` record: surfaces
(`Surface3`, `Hover`), ink (`Ink`, `Ink3`), accent tints (`Accent`,
`AccentGlow`, `AccentLine`), radii (`CardRadius`, `FrameRadius`), and per-control
style records (`Toggle`, `Slider`, `Dropdown`). Change the accent with
`WithAccent`, which also rebuilds the derived tints:

```csharp
Theme = Themes.Dark.WithAccent(new Vector4(0.85f, 0.15f, 0.15f, 1f));
```

## Your own ImGui program

To draw Laniakea UI inside an ImGui loop you already own, implement
`ILaniakeaBackend` and call `Attach` instead of `Start`:

```csharp
var frame = menu.Attach(myBackend);   // loads settings, returns a LaniakeaFrame
// every frame, between ImGui.NewFrame() and ImGui.Render():
frame.Draw();
```

Your program owns the window, size and input. Laniakea UI asks you to stop through
`ILaniakeaBackend.Close()`. Treat it as a stop signal, not permission to
synchronously destroy host renderer resources still used by that frame.
`menu.Closed` completes after the final save attempt
and the [shutdown steps](../features/errors-and-lifecycle.md#from-create-to-closed).
The ImGui context belongs to the host. **Since 1.5.0:** `Attach` leaves the
host's `ImGuiIO.IniFilename` alone. In NuGet 1.4.0 the first attached draw
clears it; don't rely on that version preserving the host layout file.
Return your window's monitor scaling from `ILaniakeaBackend.DpiScale` (it has a
default of `1`) so the menu grows on a monitor set above 100 %. With
`Attach`, an error that closes the menu shows no message box unless
`ErrorDialog` is `Always`; handle `menu.ErrorReported` instead.

### A whole backend

`samples/Laniakea.Attach.Sample` is a complete, runnable program: a normal
window, its own DX11 renderer and ImGui loop, a worker thread that changes a
setting, and Laniakea UI drawn into it. See [Samples](../getting-started/samples.mdx).

This example shows the integration points. `MyRenderer` and `MyWindow` stand
for your own renderer and window types. Use the sample for complete code.

```csharp
sealed class MyBackend(MyRenderer renderer, MyWindow window) : ILaniakeaBackend
{
    private Action? _pendingFonts;

    // A picture: upload RGBA pixels, return the id ImGui draws it with.
    public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) =>
        renderer.UploadTexture(rgba, width, height);

    // Release a picture the menu no longer needs.
    public void DestroyTexture(IntPtr texture) => renderer.FreeTexture(texture);

    // May run inside a frame. Queue the change without touching the locked atlas.
    public bool RebuildFonts(Action addFonts)
    {
        if (_pendingFonts is not null) return false;
        _pendingFonts = addFonts;
        return true;
    }

    // Before ImGui.NewFrame(): clear the atlas, add the new fonts, and upload it.
    public unsafe void ApplyFonts()
    {
        if (_pendingFonts is not { } addFonts) return;
        _pendingFonts = null;
        var io = ImGuiNET.ImGui.GetIO();
        io.Fonts.Clear();
        io.NativePtr->FontDefault = null;
        // Re-add your host fonts too if clearing this shared atlas removes them.
        addFonts();
        renderer.RebuildFontAtlas();
    }

    // Windows' scaling of your window's monitor: 1 at 100 %, 1.5 at 150 %.
    public float DpiScale => window.Dpi / 96f;

    // Unload, the panic key or menu.Stop(): end your loop.
    public void Close()
    {
        _pendingFonts = null;
        window.RequestClose();
    }
}
```

```csharp title="Program.cs"
using var menu = LaniakeaMenu.Create(new Settings(), new LaniakeaOptions { Title = "My Tool" });
var backend = new MyBackend(renderer, window);
var frame = menu.Attach(backend);

while (!window.ShouldClose && frame.IsRunning)
{
    backend.ApplyFonts();
    renderer.NewFrame();           // prepare your rendering backend
    ImGuiNET.ImGui.NewFrame();
    frame.Draw();                  // Laniakea UI's menu, panels, notifications and OnDraw
    ImGuiNET.ImGui.Render();
    renderer.Render(ImGuiNET.ImGui.GetDrawData());
    renderer.Present();
    // With Laniakea 1.5.0 or later, call frame.CompleteFrame() here.
}

menu.Dispose();                    // on this thread: closes Laniakea UI and attempts the final save
```

The backend calls run on the attach thread. `RebuildFonts` can be called
during `Attach` or inside a frame. When you accept it, queue the supplied
callback and run it before the next `ImGui.NewFrame()`. The pointer reset
in the example requires `AllowUnsafeBlocks`.

**Since 1.5.0:** If the backend is busy and returns `false` for the initial
request, the menu retries on later frames. It does not repeat a request the
backend accepted. With NuGet 1.4.0, clear any pending host font work before
`Attach` so the backend can accept the first request.

To close on the attach thread, submit or discard pending draw data before
calling `menu.Dispose()`, and dispose before destroying the renderer.
Disposing a running attached menu on another thread throws. From a worker
thread, call `menu.Stop()` and keep the host rendering until it closes.

**Since 1.5.0:** Call `frame.CompleteFrame()` on the attach thread after the
host submits or discards ImGui's draw data. A close requested inside `Draw`
may defer texture teardown until that point. A `Draw` in a later ImGui frame
can also complete a deferred close, but do not rely on another frame if the
host is stopping.

`ExcludeFromCapture`, `ShowInTaskbar` and `FlipModelSwapChain` belong to Laniakea UI's own overlay window
and do nothing with `Attach`: the window is yours.

## See also

- [Architecture and dependencies](./overview.md)
- [Custom components](../custom-components/overview.mdx)
