using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Laniakea.Persistence;

// Keep the declared/generated metadata and projection filters, but stop writing
// before an external payload exceeds the caller's byte budget.
internal static class BoundedJson
{
    public static string Write(object? value, JsonTypeInfo info, int maxBytes)
    {
        using var output = new MemoryStream();
        Serialize(value, info, maxBytes, output);
        return Encoding.UTF8.GetString(output.GetBuffer(), 0, (int)output.Length);
    }

    // Validate without building a second copy: computed properties can produce
    // much more JSON than was received.
    public static void Validate(object? value, JsonTypeInfo info, int maxBytes)
        => Serialize(value, info, maxBytes, null);

    private static void Serialize(object? value, JsonTypeInfo info, int maxBytes, MemoryStream? output)
    {
        // A custom converter can keep writing to the Utf8JsonWriter without
        // returning to the streaming serializer. Bound its buffer directly.
        using var buffer = new LimitedBuffer(maxBytes, output);
        using var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions
        {
            Encoder = info.Options.Encoder,
            Indented = info.Options.WriteIndented,
            MaxDepth = info.Options.MaxDepth == 0 ? 64 : info.Options.MaxDepth,
        });
        JsonSerializer.Serialize(writer, value, info);
        writer.Flush();
    }

    private sealed class LimitedBuffer(int maxBytes, MemoryStream? output) : IBufferWriter<byte>, IDisposable
    {
        private byte[] _buffer = [];
        private int _written;

        public void Advance(int count)
        {
            if (count > maxBytes - _written) throw TooLarge();
            output?.Write(_buffer, 0, count);
            _written += count;
        }

        public Memory<byte> GetMemory(int sizeHint = 0)
        {
            // Utf8JsonWriter may reserve the worst-case escaped size of a
            // single token (up to six bytes per UTF-16 code unit), plus its
            // usual 4 KB chunk, before the actual length is known. Allow that
            // bounded scratch space, but never commit over the byte limit.
            var remaining = maxBytes - _written;
            if (sizeHint > 6L * remaining + 4096) throw TooLarge();
            var size = Math.Max(Math.Max(sizeHint, 1), Math.Min(4096, remaining));
            if (_buffer.Length < size)
            {
                Dispose();
                _buffer = ArrayPool<byte>.Shared.Rent(size);
            }
            return _buffer.AsMemory(0, size);
        }

        public Span<byte> GetSpan(int sizeHint = 0) => GetMemory(sizeHint).Span;

        public void Dispose()
        {
            if (_buffer.Length == 0) return;
            ArrayPool<byte>.Shared.Return(_buffer, clearArray: true);
            _buffer = [];
        }

        private InvalidDataException TooLarge() => new($"JSON exceeds the {maxBytes / 1024} KB line limit.");
    }
}
