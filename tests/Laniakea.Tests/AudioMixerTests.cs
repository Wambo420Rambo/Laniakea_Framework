using Laniakea.Audio;

namespace Laniakea.Tests;

/// <summary>One audio device for every sound (the mixer), the decoded-sound cache and closing the sound thread.</summary>
public sealed class AudioMixerTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-mixer-{Guid.NewGuid():N}");

    public AudioMixerTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [Fact]
    public void Two_sounds_are_added_and_a_mono_sound_plays_on_both_sides()
    {
        var mixer = new Mixer();
        mixer.Add([1000, 1000, 1000, 1000], 1, Mixer.Rate);        // mono
        mixer.Add([200, -200, 200, -200, 200, -200], 2, Mixer.Rate); // stereo, 3 frames
        var output = new short[8];
        mixer.Render(output);
        Assert.Equal(new short[] { 1200, 800, 1200, 800, 1200, 800, 1000, 1000 }, output);
        Assert.False(mixer.Active); // both ended inside this buffer
    }

    // A quieter play shares the decoded clip and scales while mixing, instead of copying the whole clip.
    [Fact]
    public void A_voices_gain_is_applied_while_mixing_and_the_clip_is_not_changed()
    {
        short[] clip = [1000, -2000];
        var mixer = new Mixer();
        mixer.Add(clip, 1, Mixer.Rate, 0.25f);
        mixer.Add(clip, 1, Mixer.Rate, 0f); // silent: not even added
        var output = new short[4];
        mixer.Render(output);
        Assert.Equal(new short[] { 250, 250, -500, -500 }, output);
        Assert.Equal(new short[] { 1000, -2000 }, clip);
    }

    [Fact]
    public void A_sound_at_half_the_rate_takes_twice_as_long_and_is_interpolated()
    {
        var mixer = new Mixer();
        mixer.Add([0, 1000, 2000], 1, Mixer.Rate / 2);
        var output = new short[12];
        mixer.Render(output);
        Assert.Equal(new short[] { 0, 0, 500, 500, 1000, 1000, 1500, 1500, 2000, 2000, 2000, 2000 }, output[..12]);
    }

    [Fact]
    public void Loud_sounds_are_clipped_and_silence_follows_the_end()
    {
        var mixer = new Mixer();
        mixer.Add([30000], 1, Mixer.Rate);
        mixer.Add([30000], 1, Mixer.Rate);
        var output = new short[6];
        mixer.Render(output);
        Assert.Equal(new short[] { short.MaxValue, short.MaxValue, 0, 0, 0, 0 }, output);
    }

    [Fact]
    public void At_most_32_sounds_play_and_the_oldest_makes_room()
    {
        var mixer = new Mixer();
        for (var i = 0; i < Mixer.MaxVoices + 5; i++) mixer.Add([1, 1, 1, 1], 1, Mixer.Rate);
        Assert.Equal(Mixer.MaxVoices, mixer.Voices);
        mixer.Clear();
        Assert.False(mixer.Active);
    }

    [Fact]
    public void Rendering_a_buffer_allocates_nothing_once_warm()
    {
        var mixer = new Mixer();
        var long_ = new short[Mixer.Rate];
        mixer.Add(long_, 1, 44_100);
        var output = new short[960];
        mixer.Render(output);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10; i++) mixer.Render(output);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private sealed class CountingOutput : ISoundOutput, IDisposable
    {
        public int Started, Disposed;

        public void Start(short[] samples, int channels, int rate, float gain) => Started++;

        public void Collect() { }

        public void StopAll() { }

        public void Dispose() => Disposed++;
    }

    private sealed class BlockingOutput : ISoundOutput, IDisposable
    {
        public readonly ManualResetEventSlim Entered = new();
        public readonly ManualResetEventSlim Release = new();
        public int Started, Disposed, Stops;

        public void Start(short[] samples, int channels, int rate, float gain)
        {
            Interlocked.Increment(ref Started);
            Entered.Set();
            Release.Wait(TimeSpan.FromSeconds(10));
        }

        public void Collect() { }

        public void StopAll() => Interlocked.Increment(ref Stops);

        public void Dispose() => Disposed++;
    }

    [Fact]
    public void A_full_audio_queue_stays_bounded_and_still_accepts_stop_all()
    {
        var output = new BlockingOutput();
        var player = new SoundPlayer { Output = output, Failed = _ => { } };
        try
        {
            var path = Wav("queued", 10);
            player.Play(path, 1f);
            Assert.True(output.Entered.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            for (var i = 0; i < SoundPlayer.PendingJobLimit * 2; i++) player.Play(path, 1f);
            player.StopAll();

            output.Release.Set();
            Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref output.Stops) > 0, TimeSpan.FromSeconds(5)));
            Assert.InRange(output.Started, 1, SoundPlayer.PendingJobLimit);
        }
        finally
        {
            output.Release.Set();
            player.Close();
            output.Entered.Dispose();
            output.Release.Dispose();
        }
    }

    private string Wav(string name, int samples)
    {
        var path = Path.Combine(_folder, name);
        using var stream = File.Create(path);
        using var w = new BinaryWriter(stream);
        w.Write("RIFF"u8); w.Write(36 + samples * 2); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(22050);
        w.Write(22050 * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(samples * 2);
        for (var i = 0; i < samples; i++) w.Write((short)1);
        return path;
    }

    [Fact]
    public void The_decoded_sounds_kept_stay_under_the_limit_dropping_the_one_used_longest_ago()
    {
        var player = new SoundPlayer { Output = new CountingOutput(), Failed = _ => { } };
        var size = (int)(SoundPlayer.CacheSamples / 5) + 1; // five don't fit, but each is under the file limit
        var a = Wav("a.wav", size);
        var b = Wav("b.wav", size);
        var c = Wav("c.wav", size);
        var d = Wav("d.wav", size);
        var e = Wav("e.wav", size);
        player.Preload(a);
        player.Preload(b);
        player.Play(a, 1f); // a is used again: b is now the oldest
        player.Preload(c);
        player.Preload(d);
        player.Preload(e);
        Assert.True(player.Flush(TimeSpan.FromSeconds(20)));
        Assert.Equal(4L * size, player.Cached);
    }

    [Fact]
    public void Closing_frees_the_device_and_ends_the_thread_without_restart()
    {
        var output = new CountingOutput();
        var player = new SoundPlayer { Output = output, Failed = _ => { } };
        var path = Wav("x.wav", 10);
        try
        {
            player.Play(path, 1f);
            Assert.True(player.Flush(TimeSpan.FromSeconds(5)));
            player.Close();
            Assert.False(player.Running);
            Assert.Equal(1, output.Disposed);
            Assert.Equal(0, player.Cached);

            player.Play(path, 1f);
            Assert.False(player.Flush(TimeSpan.FromSeconds(5)));
            Assert.False(player.Running);
            Assert.Equal(1, output.Started);
            player.Close();
            Assert.Equal(1, output.Disposed);
        }
        finally
        {
            player.Close();
        }
    }

    [Fact]
    public void Close_waits_for_a_running_action_and_disposes_before_returning()
    {
        var output = new BlockingOutput();
        var player = new SoundPlayer { Output = output, Failed = _ => { } };
        try
        {
            player.Play(Wav("slow.wav", 10), 1f);
            Assert.True(output.Entered.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            using var closed = new ManualResetEventSlim();
            var closer = new Thread(() =>
            {
                player.Close();
                closed.Set();
            }) { IsBackground = true };
            closer.Start();
            try
            {
                Assert.False(closed.Wait(TimeSpan.FromMilliseconds(200), TestContext.Current.CancellationToken));
                Assert.Equal(0, output.Disposed);
            }
            finally
            {
                output.Release.Set();
            }

            Assert.True(closed.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            Assert.True(closer.Join(TimeSpan.FromSeconds(5)));
            Assert.False(player.Running);
            Assert.Equal(1, output.Disposed);
        }
        finally
        {
            output.Release.Set();
            player.Close();
            output.Entered.Dispose();
            output.Release.Dispose();
        }
    }

    [Fact]
    public void Close_does_not_wait_forever_or_dispose_a_busy_output_from_the_caller()
    {
        var output = new BlockingOutput();
        var player = new SoundPlayer { Output = output, Failed = _ => { } };
        var closer = new Thread(player.Close) { IsBackground = true };
        try
        {
            player.Play(Wav("stalled.wav", 10), 1f);
            Assert.True(output.Entered.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

            closer.Start();
            Assert.True(closer.Join(TimeSpan.FromSeconds(4)), "Audio shutdown waited for a stalled device call.");
            Assert.True(player.Running);
            Assert.Equal(0, output.Disposed);

            output.Release.Set();
            Assert.True(SpinWait.SpinUntil(() => !player.Running, TimeSpan.FromSeconds(5)));
            Assert.Equal(1, output.Disposed);
            Assert.Equal(0, player.Cached);
        }
        finally
        {
            output.Release.Set();
            player.Close();
            output.Entered.Dispose();
            output.Release.Dispose();
        }
    }

    [Fact]
    public void Closing_drops_pending_requests_and_does_not_block_or_revive_a_racing_play()
    {
        var output = new BlockingOutput();
        var player = new SoundPlayer { Output = output, Failed = _ => { } };
        var path = Wav("queued.wav", 10);
        var closer = new Thread(player.Close) { IsBackground = true };
        var playing = new Thread(() => player.Play(path, 1f)) { IsBackground = true };
        try
        {
            player.Play(path, 1f);
            Assert.True(output.Entered.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            player.Play(path, 1f); // already queued at the close boundary

            closer.Start();
            Assert.True(SpinWait.SpinUntil(() =>
                (closer.ThreadState & ThreadState.WaitSleepJoin) != 0 || !closer.IsAlive,
                TimeSpan.FromSeconds(5)));
            playing.Start(); // old context already captured by the public helper
            Assert.True(playing.Join(TimeSpan.FromMilliseconds(500)), "Play waited for audio shutdown.");

            output.Release.Set();
            Assert.True(closer.Join(TimeSpan.FromSeconds(5)));
            Assert.True(SpinWait.SpinUntil(() => !player.Running, TimeSpan.FromSeconds(5)));
            Assert.Equal(1, output.Started);
            Assert.Equal(1, output.Disposed);
        }
        finally
        {
            output.Release.Set();
            if (playing.IsAlive) playing.Join(TimeSpan.FromSeconds(5));
            if (closer.IsAlive) closer.Join(TimeSpan.FromSeconds(5));
            player.Close();
            output.Entered.Dispose();
            output.Release.Dispose();
        }
    }
}
