using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>A mouse button, for <see cref="Mouse"/>.</summary>
public enum MouseButton
{
    /// <summary>The left button.</summary>
    Left,
    /// <summary>The right button.</summary>
    Right,
    /// <summary>The middle button (the wheel).</summary>
    Middle,
    /// <summary>The back side button.</summary>
    Back,
    /// <summary>The forward side button.</summary>
    Forward,
}

/// <summary>
/// The mouse, from anywhere: OnDraw, panels, code pages and controls.
/// Buttons are seen even while the menu is closed and clicks go to the game
/// (read from Windows directly), so a HUD can react to them. Positions are
/// overlay pixels, the same as screen pixels.
/// <code>if (Mouse.Hovered(box)) draw.Painter.Border(box, Theme.Rgb(0xFFFFFF));</code>
/// </summary>
public static class Mouse
{
    private static readonly Key[] Keys = [Key.Mouse1, Key.Mouse2, Key.Mouse3, Key.Mouse4, Key.Mouse5];

    /// <summary>Where the mouse is.</summary>
    public static Vector2 Position => ImGui.GetIO().MousePos;

    /// <summary>How far it moved since the last frame.</summary>
    public static Vector2 Delta => Host.LaniakeaContext.Current.Mouse.Delta;

    /// <summary>
    /// Wheel turns this frame: positive away from you. Only when Laniakea UI's
    /// overlay receives the wheel, which it does while the menu takes the
    /// mouse. While the menu is closed and click-through, Windows gives the
    /// wheel to the game under the cursor, so this is 0; Laniakea UI installs no
    /// global mouse hook. With <see cref="LaniakeaApp{TSettings}.Attach"/>, your
    /// program's own mouse handling decides.
    /// </summary>
    public static float Wheel => ImGui.GetIO().MouseWheel;

    /// <summary>True while <paramref name="button"/> is held.</summary>
    public static bool Down(MouseButton button = MouseButton.Left) => Host.LaniakeaContext.Current.Mouse.Down((int)button);

    /// <summary>True on the frame <paramref name="button"/> went down.</summary>
    public static bool Clicked(MouseButton button = MouseButton.Left) => Host.LaniakeaContext.Current.Mouse.Pressed((int)button);

    /// <summary>True on the frame <paramref name="button"/> was let go.</summary>
    public static bool Released(MouseButton button = MouseButton.Left) => Host.LaniakeaContext.Current.Mouse.Released((int)button);

    /// <summary>True while the mouse is over <paramref name="area"/>.</summary>
    public static bool Hovered(Rect area) => area.Contains(Position);

    /// <summary>Reads the buttons once a frame (the runtime calls it).</summary>
    internal static void Update()
    {
        var io = ImGui.GetIO();
        var context = Host.LaniakeaContext.Current;
        var state = context.Mouse;
        // The app's key source (not Keyboard directly): the same seam binds use,
        // and tests can keep a physical mouse button from changing the result.
        for (var i = 0; i < Keys.Length; i++)
            state.Set(i, io.MouseDown[i] || context.FrameKeyDown(Keys[i]));
        state.Move(io.MousePos);
    }
}
