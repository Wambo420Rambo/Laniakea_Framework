using System.Collections.Concurrent;

namespace MockMemory;

/// <summary>
/// A pretend game process. It has the shape of the class an external tool would have
/// (Attach, Read, Write, Detach) but nothing here leaves this program: "memory" is a
/// dictionary from made-up addresses to values, filled by <see cref="MockGame"/>.
/// Every call is counted and the last ones are kept, so the menu's Memory page can show
/// what the features asked for.
/// </summary>
public sealed class MockProcess
{
    private readonly ConcurrentDictionary<ulong, object> _memory = new();
    private readonly ConcurrentQueue<string> _recent = new();

    public string? Name { get; private set; }
    public bool Attached { get; private set; }
    public long Reads => Interlocked.Read(ref _reads);
    public long Writes => Interlocked.Read(ref _writes);
    private long _reads, _writes;

    /// <summary>The last calls, newest last ("read  0x1010 -> 87.0").</summary>
    public IReadOnlyCollection<string> Recent => _recent;

    /// <summary>Snapshot of the whole fake memory, for the Memory page's table.</summary>
    public IEnumerable<KeyValuePair<ulong, object>> Dump() => _memory.OrderBy(pair => pair.Key);

    /// <summary>Mock: always "finds" the process. Only remembers the name.</summary>
    public bool Attach(string processName)
    {
        Name = processName;
        Attached = true;
        Remember($"attach {processName} (simulated)");
        return true;
    }

    public void Detach()
    {
        Remember($"detach {Name}");
        Attached = false;
    }

    /// <summary>Mock read: the value at a fake address, or the fallback if the game never wrote one.</summary>
    public T Read<T>(ulong address, T fallback = default!)
    {
        if (!Attached) return fallback;
        Interlocked.Increment(ref _reads);
        var value = _memory.TryGetValue(address, out var stored) && stored is T typed ? typed : fallback;
        Remember($"read  0x{address:X4} -> {value}");
        return value;
    }

    /// <summary>Mock write: stores a value at a fake address. The fake game picks it up next tick.</summary>
    public void Write<T>(ulong address, T value) where T : notnull
    {
        if (!Attached) return;
        Interlocked.Increment(ref _writes);
        _memory[address] = value;
        Remember($"write 0x{address:X4} <- {value}");
    }

    /// <summary>The fake game's own writes: not counted, not logged (the game owns its memory).</summary>
    internal void GameWrite<T>(ulong address, T value) where T : notnull => _memory[address] = value;

    internal T GameRead<T>(ulong address, T fallback) =>
        _memory.TryGetValue(address, out var stored) && stored is T typed ? typed : fallback;

    private void Remember(string line)
    {
        _recent.Enqueue(line);
        while (_recent.Count > 12) _recent.TryDequeue(out _);
    }
}
