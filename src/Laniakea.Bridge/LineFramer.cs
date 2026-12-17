using System;
using System.IO;
using System.Text;

namespace Laniakea.Bridge;

/// <summary>
/// Cuts the bytes read from the pipe into lines. Shared by the menu and the
/// game side. Bytes are kept until a whole line has arrived and only then
/// decoded, so a UTF-8 character split across two reads stays intact. A line
/// longer than <see cref="MaxLineBytes"/> is a broken or hostile client:
/// <see cref="Append"/> throws <see cref="InvalidDataException"/> and the
/// caller drops the connection.
/// </summary>
internal sealed class LineFramer
{
    /// <summary>The longest line either side accepts: 1 MB, the same as a share code's JSON.</summary>
    public const int MaxLineBytes = 1 << 20;
    public const int MaxNameChars = 512;

    // Conservative retained UTF-16 length plus allowance for per-entry bookkeeping.
    public static long RetainedBytes(string text) => 64L + text.Length * 2L;
    public static bool ValidName(string? name) => name is not null && name.Length <= MaxNameChars && !string.IsNullOrWhiteSpace(name);

    public static string Preview(string text, int limit = 160) =>
        text.Length <= limit ? text : text.Substring(0, limit - 3) + "...";

    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
    private readonly int _max;
    private byte[] _buffer = new byte[4096];
    private int _start, _end, _scanned;

    public LineFramer(int maxLineBytes = MaxLineBytes) => _max = maxLineBytes;

    /// <summary>
    /// The size of <paramref name="line"/> on the pipe (UTF-8 and the newline), when it
    /// is over <see cref="MaxLineBytes"/>; otherwise 0. Both sides check every line
    /// they send with it: the other side would drop the connection, reconnect
    /// and get the same line again, forever.
    /// </summary>
    public static int TooLong(string line)
    {
        var bytes = Utf8.GetByteCount(line) + 1;
        return bytes > MaxLineBytes ? bytes : 0;
    }

    /// <summary>Keeps <paramref name="count"/> bytes of <paramref name="data"/>.</summary>
    /// <exception cref="InvalidDataException">The current line is longer than the limit.</exception>
    public void Append(byte[] data, int count)
    {
        if (_end + count > _buffer.Length)
        {
            var pending = _end - _start;
            if (pending + count > _buffer.Length)
                Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, pending + count));
            Buffer.BlockCopy(_buffer, _start, _buffer, 0, pending);
            _scanned -= _start;
            _end = pending;
            _start = 0;
        }

        Buffer.BlockCopy(data, 0, _buffer, _end, count);
        _end += count;
        // Only a line still without its "\n" can be too long; whole lines are taken first.
        var newline = Array.IndexOf(_buffer, (byte)'\n', _scanned, _end - _scanned);
        if (newline < 0 && _end - _start > _max)
            throw new InvalidDataException($"A line on the bridge was longer than {_max / 1024} KB without a line break.");
    }

    /// <summary>The next whole line (without "\r\n" or "\n"), or false when none has arrived yet.</summary>
    /// <exception cref="InvalidDataException">The line is longer than the limit.</exception>
    public bool TryTake(out string line)
    {
        var newline = Array.IndexOf(_buffer, (byte)'\n', _scanned, _end - _scanned);
        if (newline < 0)
        {
            _scanned = _end;
            line = "";
            return false;
        }

        var length = newline - _start;
        if (length > _max)
            throw new InvalidDataException($"A line on the bridge was longer than {_max / 1024} KB.");
        if (length > 0 && _buffer[newline - 1] == (byte)'\r') length--;
        line = Utf8.GetString(_buffer, _start, length);
        _start = _scanned = newline + 1;
        if (_start == _end) _start = _end = _scanned = 0;
        return true;
    }
}
