namespace Laniakea.Audio;

/// <summary>
/// Mixes every playing sound into one stream (48 kHz, stereo, 16 bit), so
/// all sounds share one audio device instead of opening one each.
/// Sounds of another rate are resampled (linear), mono goes to both sides,
/// and the sum is clipped. At most <see cref="MaxVoices"/> play at once; the
/// oldest stops for a new one. Only the sound thread calls it.
/// </summary>
internal sealed class Mixer
{
    public const int Rate = 48_000;
    public const int Channels = 2;
    public const int MaxVoices = 32;

    private readonly List<Voice> _voices = [];
    private int[] _sum = [];

    private sealed class Voice(short[] samples, int channels, int rate, float gain)
    {
        public readonly short[] Samples = samples;
        public readonly float Gain = gain;
        public readonly int Channels = Math.Max(1, channels);
        public readonly double Step = rate / (double)Rate;
        public double Position;

        public int Frames => Samples.Length / Channels;
    }

    /// <summary>True while a sound is playing.</summary>
    public bool Active => _voices.Count > 0;

    public int Voices => _voices.Count;

    /// <param name="gain">The voice's volume, 0 to 1, applied as it is mixed (the clip itself is shared and never copied).</param>
    public void Add(short[] samples, int channels, int rate, float gain = 1f)
    {
        if (samples.Length == 0 || rate <= 0 || !(gain > 0f)) return;
        if (_voices.Count == MaxVoices) _voices.RemoveAt(0);
        _voices.Add(new Voice(samples, channels, rate, Math.Min(gain, 1f)));
    }

    public void Clear() => _voices.Clear();

    /// <summary>Fills <paramref name="output"/> (interleaved left, right) with the next part of every sound; silence where none plays.</summary>
    public void Render(Span<short> output)
    {
        var frames = output.Length / Channels;
        if (_sum.Length < frames * Channels) _sum = new int[frames * Channels];
        var sum = _sum.AsSpan(0, frames * Channels);
        sum.Clear();

        for (var v = _voices.Count - 1; v >= 0; v--)
        {
            var voice = _voices[v];
            var last = voice.Frames - 1;
            for (var f = 0; f < frames; f++)
            {
                var at = (int)voice.Position;
                if (at > last)
                    break;
                var next = Math.Min(at + 1, last);
                var t = voice.Position - at;
                sum[f * 2] += Sample(voice, at, next, 0, t);
                sum[f * 2 + 1] += Sample(voice, at, next, voice.Channels > 1 ? 1 : 0, t);
                voice.Position += voice.Step;
            }

            if ((int)voice.Position > last) _voices.RemoveAt(v);
        }

        for (var i = 0; i < sum.Length; i++) output[i] = (short)Math.Clamp(sum[i], short.MinValue, short.MaxValue);
        output[sum.Length..].Clear();
    }

    private static int Sample(Voice voice, int at, int next, int channel, double t)
    {
        var a = voice.Samples[at * voice.Channels + channel];
        var b = voice.Samples[next * voice.Channels + channel];
        return (int)((a + (b - a) * t) * voice.Gain);
    }
}
