using System.IO.Pipes;
using System.Text;
using Laniakea.Bridge;

namespace Laniakea.Tests;

// The game side keeps callbacks for Poll; a plugin that never polls must not grow memory without end.
public class BridgeQueueTests
{
    [Fact]
    public async Task A_plugin_that_never_polls_keeps_at_most_the_newest_callbacks()
    {
        var name = $"QueueTest-{Guid.NewGuid():N}";
        using var server = new NamedPipeServerStream("Laniakea.Bridge." + name, PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var link = LaniakeaLink.Connect(name);
        var cancellation = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation); // TimeoutException: the link never connected

        var reader = new StreamReader(server, new UTF8Encoding(false));
        var writer = new StreamWriter(server, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = false };
        Assert.StartsWith("hello\t3", reader.ReadLine());
        writer.WriteLine(Wire.Line(Wire.Hello, Wire.Protocol.ToString()));
        writer.WriteLine("ready");
        var sent = 25_000;
        for (var i = 0; i < sent; i++) writer.WriteLine($"set\tValue\t{i}");
        writer.Flush();

        var changes = new List<string>();
        link.Changed += (_, value) => changes.Add(value);
        var deadline = Environment.TickCount64 + 10_000;
        while (link.Get("Value", "") != (sent - 1).ToString() && Environment.TickCount64 < deadline) Thread.Sleep(10);
        Assert.Equal((sent - 1).ToString(), link.Get("Value", ""));

        link.Poll();

        Assert.InRange(changes.Count, 1, LaniakeaLinkLimits.MaxQueuedCallbacks);
        Assert.Equal((sent - 1).ToString(), changes[^1]); // the newest change survives
    }
    [Fact]
    public async Task A_lifecycle_only_backlog_is_bounded_and_keeps_the_final_visibility()
    {
        var name = $"LifecycleQueue-{Guid.NewGuid():N}";
        using var server = new NamedPipeServerStream(Wire.PipeName(name), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var link = LaniakeaLink.Connect(name);
        var cancellation = TestContext.Current.CancellationToken;
        await server.WaitForConnectionAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);

        using var reader = new StreamReader(server, new UTF8Encoding(false), leaveOpen: true);
        var writer = new StreamWriter(server, new UTF8Encoding(false), leaveOpen: true);
        Assert.StartsWith("hello\t3", await reader.ReadLineAsync(cancellation));
        await writer.WriteLineAsync(Wire.Line(Wire.Hello, Wire.Protocol.ToString()));
        await writer.WriteLineAsync(Wire.Line(Wire.Ready));
        for (var i = 0; i < LaniakeaLinkLimits.MaxQueuedCallbacks + 1; i++)
            await writer.WriteLineAsync(Wire.Line(Wire.Menu, i % 2 == 0 ? Wire.Open : Wire.Closed));
        // This distinct final transition follows every previous line in the stream.
        await writer.WriteLineAsync(Wire.Line(Wire.Menu, Wire.Closed));
        await writer.WriteLineAsync(Wire.Line(Wire.Set, "QueueMarker", "true"));
        await writer.FlushAsync(cancellation);
        Assert.True(SpinWait.SpinUntil(() => link.Get("QueueMarker", false), TimeSpan.FromSeconds(5)));
        server.Dispose();
        var deadline = Environment.TickCount64 + 10_000;
        var toggles = new List<bool>();
        var lost = 0;
        link.MenuToggled += toggles.Add;
        link.MenuLost += () => lost++;
        Assert.True(SpinWait.SpinUntil(() => !link.Connected && !link.MenuOpen, TimeSpan.FromSeconds(5)));
        while (lost == 0 && Environment.TickCount64 < deadline)
        {
            link.Poll();
            if (lost == 0) await Task.Delay(20, cancellation);
        }
        Assert.Equal(1, lost);
        Assert.InRange(toggles.Count, 1, LaniakeaLinkLimits.MaxQueuedCallbacks);
        Assert.False(toggles[^1]);
    }

}

// Mirrors LaniakeaLink.MaxQueuedCallbacks (internal to the bridge assembly).
internal static class LaniakeaLinkLimits
{
    public const int MaxQueuedCallbacks = 10_000;
}
