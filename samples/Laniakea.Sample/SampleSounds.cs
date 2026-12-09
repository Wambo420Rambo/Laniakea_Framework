/// <summary>
/// The sample's click sound. Real apps ship WAV or OGG files; this writes a
/// short tick next to the exe the first time so the sample needs no assets.
/// </summary>
internal static class SampleSounds
{
    public static string Click
    {
        get
        {
            var path = Path.Combine(AppContext.BaseDirectory, "click.wav");
            if (!File.Exists(path)) File.WriteAllBytes(path, Tick());
            return path;
        }
    }

    // 40 ms of a fading 1.2 kHz tone, 16-bit mono at 22 050 Hz.
    private static byte[] Tick()
    {
        const int Rate = 22050;
        var count = Rate / 25;
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write("RIFF"u8); w.Write(36 + count * 2); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(count * 2);
        for (var i = 0; i < count; i++)
            w.Write((short)(Math.Sin(i * 2 * Math.PI * 1200 / Rate) * 12000 * (1 - i / (double)count)));
        w.Flush();
        return stream.ToArray();
    }
}
