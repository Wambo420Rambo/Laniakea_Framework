using System.Buffers.Binary;

namespace Laniakea.Audio;

/// <summary>A decoded sound: 16-bit samples, interleaved by channel.</summary>
internal sealed record SoundClip(short[] Samples, int Channels, int Rate)
{
    public TimeSpan Length => TimeSpan.FromSeconds(Samples.Length / (double)Math.Max(1, Channels * Rate));
}

/// <summary>Reads WAV (PCM 8/16/24/32-bit or float) and OGG Vorbis into a <see cref="SoundClip"/>.</summary>
internal static class SoundDecoder
{
    public static SoundClip Decode(byte[] bytes)
    {
        if (bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WAVE"u8))
            return Wav(bytes);
        if (bytes.Length >= 4 && bytes.AsSpan(0, 4).SequenceEqual("OggS"u8))
            return Ogg(bytes);
        throw new InvalidDataException("not a WAV or OGG file");
    }

    private static SoundClip Wav(byte[] bytes)
    {
        int format = 0, channels = 0, rate = 0, bits = 0;
        var at = 12;
        while (at + 8 <= bytes.Length)
        {
            var id = bytes.AsSpan(at, 4);
            var size = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at + 4));
            var body = at + 8;
            if (size < 0 || body + size > bytes.Length) size = bytes.Length - body; // a truncated file plays what is there
            if (id.SequenceEqual("fmt "u8) && size >= 16)
            {
                format = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(body));
                channels = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(body + 2));
                rate = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(body + 4));
                bits = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(body + 14));
                if (format == 0xFFFE && size >= 26) format = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(body + 24));
            }
            else if (id.SequenceEqual("data"u8))
            {
                if (channels is < 1 or > 8 || rate is < 1000 or > 384000)
                    throw new InvalidDataException("the WAV file has no usable format");
                return new SoundClip(Samples(bytes.AsSpan(body, size), format, bits), channels, rate);
            }

            at = body + size + (size & 1);
        }

        throw new InvalidDataException("the WAV file has no sound data");
    }

    private static short[] Samples(ReadOnlySpan<byte> data, int format, int bits)
    {
        var width = bits / 8;
        if (width < 1 || (format != 1 && !(format == 3 && bits == 32)))
            throw new InvalidDataException($"WAV format {format} with {bits} bits isn't supported (use PCM or 32-bit float)");
        var samples = new short[data.Length / width];
        for (var i = 0; i < samples.Length; i++)
        {
            var s = data.Slice(i * width, width);
            samples[i] = format == 3
                ? ToShort(BinaryPrimitives.ReadSingleLittleEndian(s))
                : width switch
                {
                    1 => (short)((s[0] - 128) << 8),
                    2 => BinaryPrimitives.ReadInt16LittleEndian(s),
                    3 => (short)(s[1] | (s[2] << 8)),
                    _ => (short)(BinaryPrimitives.ReadInt32LittleEndian(s) >> 16),
                };
        }

        return samples;
    }

    /// <summary>
    /// The longest sound decoded, in samples (all channels): four times the player's cache,
    /// about 23 minutes of 48 kHz stereo. A small OGG can hold hours of quiet audio; decoding
    /// it would exhaust memory on the sound thread, so it is refused like any broken file.
    /// </summary>
    public const long MaxSamples = 4 * SoundPlayer.CacheSamples;

    private static SoundClip Ogg(byte[] bytes)
    {
        using var reader = new NVorbis.VorbisReader(new MemoryStream(bytes), true);
        var channels = reader.Channels;
        var samples = ReadAll(reader.TotalSamples, channels, reader.ReadSamples, MaxSamples, reader.SampleRate);
        return new SoundClip(samples, channels, reader.SampleRate);
    }

    /// <summary>
    /// Reads decoded float samples until <paramref name="read"/> returns 0. Past
    /// <paramref name="maxSamples"/> (known ahead from <paramref name="totalSamples"/> per channel,
    /// or found while reading) it throws <see cref="InvalidDataException"/>.
    /// </summary>
    internal static short[] ReadAll(long totalSamples, int channels, Func<float[], int, int, int> read, long maxSamples, int rate = 48_000)
    {
        channels = Math.Max(1, channels);
        rate = Math.Max(1, rate);
        if (totalSamples > 0 && totalSamples > maxSamples / channels) throw TooLong(maxSamples, channels, rate);
        // The header's length only sizes the start, capped: a file can claim far more than it holds.
        var samples = new List<short>(totalSamples > 0 ? (int)Math.Min(Math.Min(totalSamples * channels, maxSamples), InitialCapacity) : 1 << 16);
        var buffer = new float[4096 * channels];
        int count;
        while ((count = read(buffer, 0, buffer.Length)) > 0)
        {
            if (samples.Count + (long)count > maxSamples) throw TooLong(maxSamples, channels, rate);
            for (var i = 0; i < count; i++) samples.Add(ToShort(buffer[i]));
        }

        return [.. samples];
    }

    /// <summary>The most samples reserved before any are read (2 MB of shorts); more grows as they arrive.</summary>
    internal const int InitialCapacity = 1 << 20;

    // The limit in minutes of this file's own rate and channels (whole minutes, rounded down).
    private static InvalidDataException TooLong(long maxSamples, int channels, int rate) =>
        new($"the sound is too long (more than {maxSamples / channels / rate / 60} minutes)");

    private static short ToShort(float value) => (short)Math.Clamp(value * 32767f, -32768f, 32767f);
}
