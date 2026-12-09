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

    private static SoundClip Ogg(byte[] bytes)
    {
        using var reader = new NVorbis.VorbisReader(new MemoryStream(bytes), true);
        var channels = reader.Channels;
        var samples = new List<short>(reader.TotalSamples > 0 ? (int)Math.Min(reader.TotalSamples * channels, 50_000_000) : 1 << 16);
        var buffer = new float[4096 * channels];
        int read;
        while ((read = reader.ReadSamples(buffer, 0, buffer.Length)) > 0)
            for (var i = 0; i < read; i++) samples.Add(ToShort(buffer[i]));
        return new SoundClip([.. samples], channels, reader.SampleRate);
    }

    private static short ToShort(float value) => (short)Math.Clamp(value * 32767f, -32768f, 32767f);
}
