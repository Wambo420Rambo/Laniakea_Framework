using Laniakea.Persistence;

namespace Laniakea.Tests;

/// <summary>P1/P2: the save worker never strands work, and every write has its own temp file.</summary>
public sealed class BackgroundWriterTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-writer-{Guid.NewGuid():N}");

    public BackgroundWriterTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Flush_waits_for_the_write_in_flight_and_the_one_queued_behind_it()
    {
        using var started = new ManualResetEventSlim();
        using var gate = new ManualResetEventSlim();
        var written = new List<string>();
        var writer = new BackgroundWriter((_, text) =>
        {
            lock (written) written.Add(text);
            started.Set();
            gate.Wait();
        });

        writer.Queue(Path.Combine(_folder, "a.json"), "first");
        Assert.True(started.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        writer.Queue(Path.Combine(_folder, "a.json"), "second");

        var flushed = false;
        var wait = Task.Run(() => flushed = writer.Flush(TimeSpan.FromSeconds(5)));
        await Task.Delay(150, TestContext.Current.CancellationToken);
        Assert.False(flushed); // the worker is still holding the gate

        gate.Set();
        await wait.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(flushed);
        lock (written) Assert.Equal(["first", "second"], written);
    }

    [Fact]
    public void A_save_queued_after_the_worker_finished_starts_it_again()
    {
        var written = new List<string>();
        var writer = new BackgroundWriter((_, text) => { lock (written) written.Add(text); });

        writer.Queue(Path.Combine(_folder, "a.json"), "one");
        Assert.True(writer.Flush(TimeSpan.FromSeconds(5)));
        writer.Queue(Path.Combine(_folder, "a.json"), "two");
        Assert.True(writer.Flush(TimeSpan.FromSeconds(5)));

        lock (written) Assert.Equal(["one", "two"], written);
    }

    [Fact]
    public void A_timed_out_write_is_still_written_when_the_disk_comes_back()
    {
        using var gate = new ManualResetEventSlim();
        var writer = new BackgroundWriter((path, text) =>
        {
            gate.Wait();
            BackgroundWriter.WriteFile(path, text);
        });
        var path = Path.Combine(_folder, "late.json");

        Assert.False(writer.Write(path, "late", TimeSpan.FromMilliseconds(100)));
        gate.Set();
        Assert.True(writer.Flush(TimeSpan.FromSeconds(5)));
        Assert.Equal("late", File.ReadAllText(path));
    }

    [Fact]
    public void Every_write_uses_its_own_temp_file_and_leaves_none_behind()
    {
        var path = Path.Combine(_folder, "settings.json");
        var names = Enumerable.Range(0, 100).Select(_ => BackgroundWriter.TemporaryPath(path)).ToHashSet();
        Assert.Equal(100, names.Count);
        Assert.All(names, name => Assert.EndsWith(".tmp", name));

        BackgroundWriter.WriteFile(path, "final");
        Assert.Equal("final", File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));
    }
}
