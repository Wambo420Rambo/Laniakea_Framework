using System.Runtime.InteropServices;

namespace Laniakea.Audio;

/// <summary>
/// Plays through Windows' waveOut (winmm, built into every Windows) on one
/// device: every sound goes through a <see cref="Mixer"/>, which fills a few
/// short buffers that are queued one after the other. The device opens with
/// the first sound and closes after <see cref="IdleMilliseconds"/> of silence.
/// Only the sound thread calls this.
/// </summary>
internal sealed partial class WaveOutput : ISoundOutput, IDisposable
{
    private const uint WaveMapper = 0xFFFFFFFF;
    private const int Done = 1;
    private const int BufferFrames = Mixer.Rate / 100; // 10 ms
    private const int BufferCount = 6;                 // up to 60 ms ahead
    public const long IdleMilliseconds = 2000;

    private static readonly int HeaderSize = Marshal.SizeOf<WaveHeader>();
    private static readonly int FlagsOffset = (int)Marshal.OffsetOf<WaveHeader>(nameof(WaveHeader.Flags));

    private readonly Mixer _mixer = new();
    private readonly short[] _scratch = new short[BufferFrames * Mixer.Channels];
    private readonly IntPtr[] _headers = new IntPtr[BufferCount];
    private readonly IntPtr[] _data = new IntPtr[BufferCount];
    private readonly bool[] _queued = new bool[BufferCount];
    private IntPtr _device;
    private long _quietSince;

    public bool Busy => _device != IntPtr.Zero;

    public void Start(short[] samples, int channels, int rate, float gain)
    {
        _mixer.Add(samples, channels, rate, gain);
        if (_device == IntPtr.Zero && !Open()) _mixer.Clear(); // no audio device
        Fill();
    }

    public void Collect()
    {
        if (_device == IntPtr.Zero) return;
        Fill();
        if (_mixer.Active || _queued.Any(q => q))
        {
            _quietSince = Environment.TickCount64;
            return;
        }

        if (Environment.TickCount64 - _quietSince >= IdleMilliseconds) Close();
    }

    public void StopAll()
    {
        _mixer.Clear();
        if (_device == IntPtr.Zero) return;
        _ = waveOutReset(_device); // every queued buffer comes back as done
        Fill();
    }

    /// <summary>Closes the device and frees the buffers (the app closed).</summary>
    public void Dispose()
    {
        _mixer.Clear();
        Close();
        for (var i = 0; i < BufferCount; i++)
        {
            if (_headers[i] != IntPtr.Zero) Marshal.FreeHGlobal(_headers[i]);
            if (_data[i] != IntPtr.Zero) Marshal.FreeHGlobal(_data[i]);
            _headers[i] = _data[i] = IntPtr.Zero;
        }
    }

    private bool Open()
    {
        var format = new WaveFormat
        {
            Tag = 1,
            Channels = Mixer.Channels,
            Rate = Mixer.Rate,
            BlockAlign = Mixer.Channels * 2,
            AverageBytes = Mixer.Rate * Mixer.Channels * 2,
            Bits = 16,
        };
        if (waveOutOpen(out var device, WaveMapper, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0) return false;
        _device = device;
        _quietSince = Environment.TickCount64;
        for (var i = 0; i < BufferCount; i++)
        {
            if (_headers[i] == IntPtr.Zero) _headers[i] = Marshal.AllocHGlobal(HeaderSize);
            if (_data[i] == IntPtr.Zero) _data[i] = Marshal.AllocHGlobal(_scratch.Length * 2);
            _queued[i] = false;
        }

        return true;
    }

    // Hands finished buffers back and queues new ones while a sound is playing.
    private void Fill()
    {
        if (_device == IntPtr.Zero) return;
        for (var i = 0; i < BufferCount; i++)
        {
            if (_queued[i])
            {
                if ((Marshal.ReadInt32(_headers[i], FlagsOffset) & Done) == 0) continue;
                _ = waveOutUnprepareHeader(_device, _headers[i], HeaderSize);
                _queued[i] = false;
            }

            if (!_mixer.Active) continue;
            _mixer.Render(_scratch);
            Marshal.Copy(_scratch, 0, _data[i], _scratch.Length);
            Marshal.StructureToPtr(new WaveHeader { Data = _data[i], Length = _scratch.Length * 2 }, _headers[i], false);
            if (waveOutPrepareHeader(_device, _headers[i], HeaderSize) != 0) continue;
            if (waveOutWrite(_device, _headers[i], HeaderSize) != 0)
            {
                _ = waveOutUnprepareHeader(_device, _headers[i], HeaderSize);
                continue;
            }

            _queued[i] = true;
        }
    }

    private void Close()
    {
        if (_device == IntPtr.Zero) return;
        _ = waveOutReset(_device);
        for (var i = 0; i < BufferCount; i++)
        {
            if (_queued[i]) _ = waveOutUnprepareHeader(_device, _headers[i], HeaderSize);
            _queued[i] = false;
        }

        _ = waveOutClose(_device);
        _device = IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WaveFormat
    {
        public short Tag;
        public short Channels;
        public int Rate;
        public int AverageBytes;
        public short BlockAlign;
        public short Bits;
        public short Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        public IntPtr Data;
        public int Length;
        public int Recorded;
        public IntPtr User;
        public int Flags;
        public int Loops;
        public IntPtr Next;
        public IntPtr Reserved;
    }

    [LibraryImport("winmm.dll")] private static partial int waveOutOpen(out IntPtr device, uint id, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);
    [LibraryImport("winmm.dll")] private static partial int waveOutPrepareHeader(IntPtr device, IntPtr header, int size);
    [LibraryImport("winmm.dll")] private static partial int waveOutUnprepareHeader(IntPtr device, IntPtr header, int size);
    [LibraryImport("winmm.dll")] private static partial int waveOutWrite(IntPtr device, IntPtr header, int size);
    [LibraryImport("winmm.dll")] private static partial int waveOutReset(IntPtr device);
    [LibraryImport("winmm.dll")] private static partial int waveOutClose(IntPtr device);
}
