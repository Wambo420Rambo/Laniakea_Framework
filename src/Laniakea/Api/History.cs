namespace Laniakea;

/// <summary>
/// The last <see cref="Capacity"/> values of something that changes over
/// time (frame rate, ping), oldest first, for <see cref="Ui.Graph(string, History, float, float, float, string, string, string)"/>.
/// Adding past the capacity drops the oldest. Safe to add from any thread.
/// <code>var fps = new History(120);  // each frame: fps.Add(ImGui.GetIO().Framerate);</code>
/// </summary>
public sealed class History(int capacity)
{
    private readonly float[] _values = new float[Math.Max(2, capacity)];
    private readonly Lock _lock = new();
    private int _start;

    /// <summary>The most values kept.</summary>
    public int Capacity => _values.Length;

    /// <summary>How many values there are now.</summary>
    public int Count { get; private set; }

    /// <summary>The value <paramref name="index"/> places after the oldest.</summary>
    public float this[int index]
    {
        get
        {
            lock (_lock)
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return _values[(_start + index) % _values.Length];
            }
        }
    }

    /// <summary>The newest value (0 while empty).</summary>
    public float Latest
    {
        get
        {
            lock (_lock) return Count == 0 ? 0f : _values[(_start + Count - 1) % _values.Length];
        }
    }

    /// <summary>Adds a value at the new end.</summary>
    public void Add(float value)
    {
        lock (_lock)
        {
            if (Count < _values.Length)
            {
                _values[(_start + Count) % _values.Length] = value;
                Count++;
                return;
            }
            _values[_start] = value;
            _start = (_start + 1) % _values.Length;
        }
    }

    /// <summary>Removes every value.</summary>
    public void Clear()
    {
        lock (_lock) (_start, Count) = (0, 0);
    }

    /// <summary>Copies the values, oldest first, into <paramref name="into"/>; returns how many.</summary>
    public int CopyTo(Span<float> into)
    {
        lock (_lock)
        {
            var n = Math.Min(Count, into.Length);
            for (var i = 0; i < n; i++) into[i] = _values[(_start + Count - n + i) % _values.Length];
            return n;
        }
    }
}
