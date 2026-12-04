using System.Buffers.Binary;
using System.Text;

namespace Boom.Remake.Assets;

internal sealed class FevSection(ReadOnlyMemory<byte> bytes)
{
    private const int START = 0, WORD = sizeof(int), NEXT = 1, ALIGNMENT = 2, CHUNK_HEADER = WORD + WORD;
    private const byte TERMINATOR = 0;
    private int _position;

    public int Remaining => bytes.Length - _position;

    public ReadOnlyMemory<byte> Take(int size)
    {
        if (size < START || size > Remaining)
            throw new InvalidDataException("FEV field extends beyond its section.");

        var value = bytes.Slice(_position, size);
        _position += size;
        return value;
    }

    public int Word() => BinaryPrimitives.ReadInt32LittleEndian(Take(WORD).Span);

    public int Count(int minimumBytes)
    {
        var count = Word();
        if (count < START || count > Remaining / minimumBytes)
            throw new InvalidDataException("FEV count exceeds its section.");

        return count;
    }

    public string Name()
    {
        var value = Take(Word()).Span;
        if (value.IsEmpty || value[^NEXT] != TERMINATOR || value[..^NEXT].Contains(TERMINATOR))
            throw new InvalidDataException("Expected a terminated FEV name.");

        return Encoding.UTF8.GetString(value[..^NEXT]);
    }

    public Dictionary<string, ReadOnlyMemory<byte>> Chunks()
    {
        var chunks = new Dictionary<string, ReadOnlyMemory<byte>>(StringComparer.Ordinal);
        var maximum = Remaining / CHUNK_HEADER;
        Enumerable.Range(START, maximum).All(_ => ReadChunkAndContinue());
        if (Remaining != START)
            throw new InvalidDataException("Truncated FEV RIFF chunk header.");

        return chunks;

        bool ReadChunkAndContinue()
        {
            var tag = Encoding.ASCII.GetString(Take(WORD).Span);
            var length = Word();
            if (!chunks.TryAdd(tag, Take(length)))
                throw new InvalidDataException($"Duplicate FEV chunk {tag}.");

            Take(length % ALIGNMENT);
            return Remaining != START;
        }
    }
}
