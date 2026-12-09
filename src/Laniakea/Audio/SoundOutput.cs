namespace Laniakea.Audio;

/// <summary>Where sounds go: the Windows audio device, or a fake in tests.</summary>
internal interface ISoundOutput
{
    /// <summary>Starts <paramref name="samples"/> (already at their final volume). Must not block.</summary>
    void Start(short[] samples, int channels, int rate);

    /// <summary>Frees sounds that have finished. Called often from the sound thread.</summary>
    void Collect();

    /// <summary>Stops every sound.</summary>
    void StopAll();
}

/// <summary>A sound output that plays nothing (off Windows).</summary>
internal sealed class SilentOutput : ISoundOutput
{
    public void Start(short[] samples, int channels, int rate) { }

    public void Collect() { }

    public void StopAll() { }
}
