using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Laniakea.Bridge;
using Xunit;

namespace Laniakea.Tests.Shared;

// Run exactly the same game-side serialization and pipe regressions on .NET 10
// and .NET Framework 4.8, without requiring the actual menu or a window.
public sealed class BridgeSerializationLimitTests
{
    private sealed class Node
    {
        private readonly Action _visited;
        public Node(Action visited) => _visited = visited;
        private readonly List<Node> _neighbors = new();
        public List<Node> Neighbors { get { _visited(); return _neighbors; } }
        public void Connect(Node node) => _neighbors.Add(node);
    }

    private static Node[] DenseGraph()
    {
        // A broken writer must fail the test, not continue expanding for minutes
        // or consume all the test runner's memory before the assertion can run.
        var reads = 0;
        var nodes = Enumerable.Range(0, 12).Select(_ => new Node(() =>
        {
            if (++reads > 100_000) throw new InvalidOperationException("Excessive graph traversal.");
        })).ToArray();
        foreach (var node in nodes)
            foreach (var other in nodes)
                if (!ReferenceEquals(node, other)) node.Connect(other);
        return nodes;
    }

    [Fact]
    public void Twelve_fully_interconnected_objects_are_rejected_within_one_second()
    {
        var graph = DenseGraph();
        var watch = Stopwatch.StartNew();
        var error = Assert.Throws<InvalidDataException>(() => Values.Format(graph));
        Assert.Contains("line limit", error.Message);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"JSON writing took {watch.ElapsedMilliseconds} ms.");
    }

    [Fact]
    public void A_huge_json_string_and_its_escapes_are_bounded_while_writing()
    {
        Assert.Throws<InvalidDataException>(() => Values.Format(new[] { new string('a', LineFramer.MaxLineBytes) }));
        Assert.Throws<InvalidDataException>(() => Values.Format(new[] { new string('\u0001', LineFramer.MaxLineBytes / 6 + 1) }));
        Assert.Equal("[\"ok\"]", Values.Format(new[] { "ok" }));
    }

    private sealed class CyclicKey : System.Collections.IEnumerable
    {
        public readonly System.Collections.Hashtable Owner = new();
        private int _reads;
        public CyclicKey() => Owner.Add(this, 1);
        public System.Collections.IEnumerator GetEnumerator()
        {
            // Before the fix a fresh writer was started for this key each time.
            // Fail safely if the guard regresses, rather than overflowing the stack.
            if (++_reads > 100) throw new InvalidOperationException("Excessive key traversal.");
            yield return Owner;
        }
    }

    [Fact]
    public void Dictionary_keys_cannot_restart_the_JSON_writer()
    {
        var key = new CyclicKey();
        Assert.Contains("dictionary key", Assert.Throws<InvalidDataException>(() => Values.Format(key.Owner)).Message);
        Assert.Equal("{\"42\":\"ok\"}", Values.Format(new Dictionary<int, string> { [42] = "ok" }));
        Assert.Equal("{\"plain\":1}", Values.Format(new Dictionary<string, int> { ["plain"] = 1 }));
    }

    [Fact]
    public void Wire_lines_reject_huge_text_utf8_and_escapes_before_allocating_the_line()
    {
        foreach (var text in new[] { new string('x', LineFramer.MaxLineBytes), new string('\\', LineFramer.MaxLineBytes / 2), new string('\u20ac', LineFramer.MaxLineBytes / 2) })
        {
            Assert.False(Wire.TryBoundedLine(Wire.Publish, "name", text, out var line, out var bytes));
            Assert.Empty(line);
            Assert.True(bytes > LineFramer.MaxLineBytes);
        }
        Assert.True(Wire.TryBoundedLine(Wire.Publish, "n", "a\tb\nc", out var valid, out var size));
        Assert.Equal(Wire.Line(Wire.Publish, "n", "a\tb\nc"), valid);
        Assert.Equal(0, size);
    }

    private sealed class BadGetter
    {
        public int Value => throw new InvalidOperationException("getter failed");
    }

    [Fact]
    public void Invalid_updates_are_skipped_warn_once_and_the_same_connection_remains_usable()
    {
        var name = "formats-" + Guid.NewGuid().ToString("N");
        using var menu = new FakeMenu(name, ("Setting", "1"));
        using var link = LaniakeaLink.Connect(name);
        var log = new List<string>();
        var lost = 0;
        link.Log += log.Add;
        link.MenuLost += () => lost++;
        Assert.True(SpinWait.SpinUntil(() => link.Connected, 10_000), link.Problem ?? "The fake menu did not connect.");

        for (var i = 0; i < 2; i++)
        {
            link.Publish("Sample", new[] { new BadGetter() });
            link.Set("Setting", new[] { new BadGetter() });
            link.Publish("Graph", DenseGraph());
            link.Publish("Map", new CyclicKey().Owner);
        }

        link.Publish("Sample", 42);
        link.Set("Setting", 9);
        Assert.True(menu.Heard.TryTake(out var sample, 5000, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { Wire.Publish, "Sample", "42" }, sample!.ToArray());
        Assert.True(menu.Heard.TryTake(out var setting, 5000, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { Wire.Put, "Setting", "9" }, setting!.ToArray());
        link.Poll();
        Assert.Single(log, line => line.Contains("Publish(\"Sample\")") && line.Contains("getter failed"));
        Assert.Single(log, line => line.Contains("Set(\"Setting\")") && line.Contains("getter failed"));
        Assert.Single(log, line => line.Contains("Publish(\"Graph\")") && line.Contains("line limit"));
        Assert.Single(log, line => line.Contains("Publish(\"Map\")") && line.Contains("dictionary key"));
        Assert.True(link.Connected);
        Assert.Equal(0, lost);
        Assert.Equal(1, link.Get("Setting", -1));
    }
}
