namespace Laniakea;

public readonly partial struct ControlContext
{
    /// <summary>True while this control is capturing keys (see <see cref="StartKeyCapture"/>).</summary>
    public bool CapturingKeys => _interaction.CaptureOwner == Id;

    /// <summary>
    /// Starts capturing keys for this control. While capturing, the menu key
    /// does not hide the menu. Call <see cref="StopKeyCapture"/> when done.
    /// </summary>
    public void StartKeyCapture() => _interaction.StartCapture(Id);

    /// <summary>Stops waiting for a key (started with <see cref="StartKeyCapture"/>).</summary>
    public void StopKeyCapture() => _interaction.StopCapture(Id);

    /// <summary>Call each frame while still capturing, so a capture whose row stops drawing is dropped (not left dangling).</summary>
    internal void KeepKeyCapture() => _interaction.MarkCaptureDrawn();

    /// <summary>True while <paramref name="key"/> is held, anywhere in Windows.</summary>
    public bool IsKeyDown(Key key) => App.FrameKeyDown(key);

    /// <summary>The menu and panic keys. They can't be bound to settings.</summary>
    public bool IsReserved(Key key) => _interaction.IsReserved(key);
}
