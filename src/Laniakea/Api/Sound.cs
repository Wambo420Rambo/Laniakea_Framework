namespace Laniakea;

/// <summary>
/// Short sounds from anywhere: a click, a hit, an alert. WAV and OGG files are
/// read once and kept; playing never waits, and sounds overlap. Silent off
/// Windows and when no audio device is there.
/// <code>if (ui.Button("Test")) Sound.Play("sounds/hit.wav", 0.8f);</code>
/// </summary>
public static class Sound
{
    private static Laniakea.Audio.SoundPlayer Player => Host.LaniakeaContext.Current.Sound;

    /// <summary>Plays <paramref name="path"/> at <paramref name="volume"/> (0 to 1) times <see cref="Master"/>. A file that can't be read shows a notification once.</summary>
    public static void Play(string path, float volume = 1f)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Player.Play(path, volume);
    }

    /// <summary>Reads and decodes <paramref name="path"/> now, in the background, so its first <see cref="Play"/> starts at once.</summary>
    public static void Preload(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Player.Preload(path);
    }

    /// <summary>Stops every sound that is playing.</summary>
    public static void StopAll() => Player.StopAll();

    /// <summary>
    /// The volume every sound is multiplied by, 0 to 1. A <see cref="VolumeAttribute"/>
    /// row sets it; so can your code.
    /// </summary>
    public static float Master
    {
        get => Player.Master;
        set => Player.Master = value;
    }
}
