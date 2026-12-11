namespace Laniakea.Audio;

/// <summary>Where sounds go: the Windows audio device, or a fake in tests.</summary>
internal interface ISoundOutput
{
    /// <summary>Starts <paramref name="samples"/> at <paramref name="gain"/> (0 to 1, applied while mixing: no copy of the clip). Must not block.</summary>
    void Start(short[] samples, int channels, int rate, float gain);

    /// <summary>Frees sounds that have finished. Called often from the sound thread.</summary>
    void Collect();

    /// <summary>Stops every sound.</summary>
    void StopAll();

    /// <summary>True while the output needs <see cref="Collect"/> called often (a device is open); false lets the sound thread sleep until there is work.</summary>
    bool Busy => false;
}

/// <summary>A sound output that plays nothing (off Windows).</summary>
internal sealed class SilentOutput : ISoundOutput
{
    public void Start(short[] samples, int channels, int rate, float gain) { }

    public void Collect() { }

    public void StopAll() { }
}
