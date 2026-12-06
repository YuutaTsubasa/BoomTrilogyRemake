using System.Buffers.Binary;
using System.Text;

namespace Boom.Remake.Assets;

public readonly record struct CryModelChunk(uint Type, ReadOnlyMemory<byte> Data, int Version = CryModelChunk.UNVERSIONED)
{
    private const byte TERMINATOR = 0;
    private const int MISSING = -1;
    public const int UNVERSIONED = 0;

    public int Int(int at) => BinaryPrimitives.ReadInt32BigEndian(Data.Span[at..]);
    public float Float(int at) => BinaryPrimitives.ReadSingleBigEndian(Data.Span[at..]);
    public int UInt16(int at) => BinaryPrimitives.ReadUInt16BigEndian(Data.Span[at..]);

    public string Text(int at, int size)
    {
        var field = Data.Span.Slice(at, size);
        var end = field.IndexOf(TERMINATOR);
        return Encoding.UTF8.GetString(end == MISSING ? field : field[..end]);
    }
}

public static class CryModelChunks
{
    private const int WORD = sizeof(int), ZERO = 0;
    private const int HEADER_BYTES = 20, TABLE_OFFSET = 16, ENTRY_BYTES = 20, CHUNK_HEADER = 16;
    private const int FILE_OFFSET = 8, CHUNK_ID = 12, CHUNK_LENGTH = 16;
    private static readonly byte[] MAGIC = "CryTek"u8.ToArray();

    public static IReadOnlyDictionary<int, CryModelChunk> Read(ReadOnlyMemory<byte> model)
    {
        if (model.Length < HEADER_BYTES || !model.Span.StartsWith(MAGIC))
            throw new InvalidDataException("Missing CryTek model header.");

        var table = Word(TABLE_OFFSET);
        if (table < HEADER_BYTES || table > model.Length - WORD)
            throw new InvalidDataException("Invalid CryTek chunk table offset.");

        var count = Word(table);
        var entries = table + WORD;
        if (count < ZERO || count > (model.Length - entries) / ENTRY_BYTES)
            throw new InvalidDataException("Invalid CryTek chunk count.");

        var tableEnd = entries + count * ENTRY_BYTES;
        var chunks = new Dictionary<int, CryModelChunk>();
        return Enumerable.Range(ZERO, count).Aggregate(chunks, ReadEntry);

        Dictionary<int, CryModelChunk> ReadEntry(Dictionary<int, CryModelChunk> result, int index)
        {
            var entry = entries + index * ENTRY_BYTES;
            var offset = Word(entry + FILE_OFFSET);
            var length = Word(entry + CHUNK_LENGTH);
            if (offset < HEADER_BYTES || length < CHUNK_HEADER || offset > model.Length - length
                || (offset < tableEnd && offset + length > table))
                throw new InvalidDataException("Invalid CryTek chunk extent.");

            var type = BinaryPrimitives.ReadUInt32LittleEndian(model.Span[entry..]);
            var payload = model.Slice(offset + CHUNK_HEADER, length - CHUNK_HEADER);
            if (!result.TryAdd(Word(entry + CHUNK_ID), new(type, payload, Word(entry + WORD))))
                throw new InvalidDataException("Duplicate CryTek chunk ID.");

            return result;
        }

        int Word(int at) => BinaryPrimitives.ReadInt32LittleEndian(model.Span[at..]);
    }
}
