using Laniakea.Host;

namespace Laniakea.Tests;

public sealed class ShutdownReportingTests
{
    [Fact]
    public async Task Shutdown_reporting_is_nonfatal_without_a_dialog_even_if_the_log_cannot_be_written()
    {
        // A file cannot be used as either log directory, including the fallback.
        var blocked = Path.GetTempFileName();
        try
        {
            var sink = new ErrorSink("Test", () => Path.Combine(blocked, "error.log"),
                ErrorDialog.Always, fallbackFolder: blocked);
            var received = new TaskCompletionSource<LaniakeaError>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var release = new ManualResetEventSlim();
            var count = 0;
            sink.Reported = report =>
            {
                Interlocked.Increment(ref count);
                received.TrySetResult(report);
                release.Wait(TimeSpan.FromSeconds(10));
            };

            var prepared = sink.PrepareShutdownReport("Saving settings at shutdown", new IOException("test"));
            var completion = sink.ReportAfterClose(prepared);
            try
            {
                var report = await received.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                Assert.False(report.Fatal);
                Assert.Null(report.LogFile);
                Assert.Equal("Saving settings at shutdown", report.Where);
                Assert.False(completion.IsCompleted); // a blocked subscriber is on the background path
            }
            finally
            {
                release.Set();
                await completion.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
            Assert.Equal(1, count);
        }
        finally
        {
            File.Delete(blocked);
        }
    }
}
