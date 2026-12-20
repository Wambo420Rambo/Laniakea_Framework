using Laniakea.Audio;
using Laniakea.Host;
using Laniakea.Overlay;

namespace Laniakea.Tests;

// The GPU fallback notice and long sounds.
public sealed class RuntimeFallbackTests
{
    // B4: a fallback to software rendering is said once per app, with its HRESULT in the log.
    [Fact]
    public void A_fallback_to_software_rendering_is_reported_once()
    {
        var notices = new Notifications.State();
        var warnings = new List<string>();
        var faults = new Faults.State { Notices = notices, Warned = warnings.Add };
        Assert.True(SoftwareRendering.Report(faults, unchecked((int)0x887A0004)));
        Assert.False(SoftwareRendering.Report(faults, unchecked((int)0x887A0004))); // a device recovery
        var warning = Assert.Single(warnings);
        Assert.Contains("0x887A0004", warning);
        lock (notices.Gate) Assert.Single(notices.Items);
    }

    // B7: a sound longer than the limit is a normal error, found before or while it is read.
    [Fact]
    public void A_sound_past_the_length_limit_is_refused_before_it_is_read()
    {
        var reads = 0;
        var error = Assert.Throws<InvalidDataException>(() =>
            SoundDecoder.ReadAll(totalSamples: 1_000_000, channels: 2, (buffer, offset, count) => { reads++; return count; }, maxSamples: 1000));
        Assert.Contains("too long", error.Message);
        Assert.Equal(0, reads);
    }

    // Review V9: the minutes in the message follow the file's own rate and channels.
    [Theory]
    [InlineData(2, 48_000, 2)]
    [InlineData(1, 48_000, 4)]
    [InlineData(1, 22_050, 9)]
    public void The_length_limit_message_counts_minutes_of_this_file(int channels, int rate, int minutes)
    {
        var error = Assert.Throws<InvalidDataException>(() =>
            SoundDecoder.ReadAll(totalSamples: 100_000_000, channels, (buffer, offset, count) => count, maxSamples: 12_000_000, rate));
        Assert.Contains($"more than {minutes} minutes", error.Message);
    }

    [Fact]
    public void A_sound_of_unknown_length_stops_at_the_limit()
    {
        var reads = 0;
        Assert.Throws<InvalidDataException>(() =>
            SoundDecoder.ReadAll(totalSamples: 0, channels: 2, (buffer, offset, count) => { reads++; return count; }, maxSamples: 20_000));
        Assert.InRange(reads, 1, 5); // not read forever
    }

    [Fact]
    public void A_sound_inside_the_limit_reads_whole()
    {
        var left = 10_000;
        var samples = SoundDecoder.ReadAll(totalSamples: 5_000, channels: 2, (buffer, offset, count) =>
        {
            var n = Math.Min(count, left);
            Array.Fill(buffer, 0.5f, offset, n);
            left -= n;
            return n;
        }, maxSamples: 10_000);
        Assert.Equal(10_000, samples.Length);
        Assert.All(samples, s => Assert.Equal(16383, s));
    }

    private sealed class FailingOutput : ISoundOutput
    {
        public int Collects, Stops;
        public bool Busy => true;
        public void Start(short[] samples, int channels, int rate, float gain) { }
        public void Collect()
        {
            Interlocked.Increment(ref Collects);
            throw new InvalidOperationException("device gone");
        }

        public void StopAll() => Interlocked.Increment(ref Stops);
    }

    // B7: a failing Collect is reported once, stops the sounds, and the sound thread keeps working.
    [Fact]
    public void A_failing_collect_is_reported_once_and_the_sound_thread_lives_on()
    {
        var output = new FailingOutput();
        var failures = new List<string>();
        var player = new SoundPlayer { Output = output, Failed = message => { lock (failures) failures.Add(message); } };
        try
        {
            for (var i = 0; i < 3; i++) Assert.True(player.Flush(TimeSpan.FromSeconds(5))); // each job ends with a Collect
            // Flush ends when its job ran; the Collect after it can still be running: wait for the third.
            Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref output.Collects) >= 3, TimeSpan.FromSeconds(5))); // failed three times, reported once (below)
            Assert.True(player.Flush(TimeSpan.FromSeconds(5))); // still running
            Assert.True(player.Running);
            lock (failures) Assert.Single(failures, f => f.Contains("device gone"));
            Assert.True(Volatile.Read(ref output.Stops) >= 1);
        }
        finally
        {
            player.Close();
        }
    }

    // Review V4: a device that keeps failing doesn't keep the sound thread spinning every 15 ms.
    [Fact]
    public void A_broken_device_lets_the_sound_thread_sleep()
    {
        var output = new FailingOutput();
        var player = new SoundPlayer { Output = output, Failed = _ => { } };
        try
        {
            Assert.True(player.Flush(TimeSpan.FromSeconds(5)));
            var after = Volatile.Read(ref output.Collects);
            Thread.Sleep(300); // twenty 15 ms rounds before the fix
            Assert.InRange(Volatile.Read(ref output.Collects) - after, 0, 1);
            Assert.True(player.Running);
        }
        finally
        {
            player.Close();
        }
    }
}