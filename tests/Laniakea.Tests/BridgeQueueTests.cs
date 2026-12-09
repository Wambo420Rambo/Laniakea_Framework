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
        writer.WriteLine("hello\t2");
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
}

// Mirrors LaniakeaLink.MaxQueuedCallbacks (internal to the bridge assembly).
internal static class LaniakeaLinkLimits
{
    public const int MaxQueuedCallbacks = 10_000;
}
