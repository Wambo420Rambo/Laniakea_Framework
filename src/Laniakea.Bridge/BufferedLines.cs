using System;
using System.Collections.Generic;
using System.Threading;

namespace Laniakea.Bridge;

// One session, one consumer. A small byte budget supplements the line count:
// retaining many individually valid lines must not exhaust the host's heap.
internal sealed class BufferedLines(int countLimit, int byteLimit = 8 * 1024 * 1024) : IDisposable
{
    private readonly struct Item(string line, string? latestKey, long bytes)
    {
        public readonly string Line = line;
        public readonly string? LatestKey = latestKey;
        public readonly long Bytes = bytes;
    }

    private readonly object _gate = new();
    private readonly SemaphoreSlim _ready = new(0);
    private readonly LinkedList<Item> _lines = new();
    private readonly Dictionary<string, LinkedListNode<Item>> _latest = new(StringComparer.Ordinal);
    private long _bytes;
    private bool _disposed;

    public int Count { get { lock (_gate) return _lines.Count; } }

    public bool TryAdd(string line, string? latestKey = null)
    {
        var bytes = LineFramer.RetainedBytes(line) + (latestKey is null ? 0 : LineFramer.RetainedBytes(latestKey));
        lock (_gate)
        {
            if (_disposed) return false;
            if (latestKey is not null && _latest.TryGetValue(latestKey, out var item))
            {
                if (_bytes - item.Value.Bytes + bytes > byteLimit) return false;
                _bytes += bytes - item.Value.Bytes;
                item.Value = new Item(line, latestKey, bytes);
                // Keep notes and other lines in order; this is the latest sample.
                _lines.Remove(item);
                _lines.AddLast(item);
                return true;
            }

            if (_lines.Count >= countLimit || _bytes + bytes > byteLimit) return false;
            var node = _lines.AddLast(new Item(line, latestKey, bytes));
            if (latestKey is not null) _latest.Add(latestKey, node);
            _bytes += bytes;
            _ready.Release();
            return true;
        }
    }

    public bool TryTake(out string line, int milliseconds, CancellationToken token)
    {
        line = "";
        if (!_ready.Wait(milliseconds, token)) return false;
        lock (_gate)
        {
            if (_lines.First is not { } first) return false;
            _lines.RemoveFirst();
            var value = first.Value;
            if (value.LatestKey is not null) _latest.Remove(value.LatestKey);
            _bytes -= value.Bytes;
            line = value.Line;
            return true;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _lines.Clear();
            _latest.Clear();
            _bytes = 0;
            _ready.Dispose(); // The consumer has already joined.
        }
    }
}
