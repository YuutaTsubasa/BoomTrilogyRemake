using System.Buffers.Binary;
using System.Text;

namespace Boom.Remake.Assets.Handheld;

public sealed class CardAssetReader : IDisposable
{
    private readonly record struct Table(long Start, int Bytes, int RecordBytes);
    private readonly record struct Entry(int Offset, int ChildDirectory, int ChildFile, long DataOffset, long Size);
    private const int IVFC_BYTES = 96, MASTER_BYTES = 8, LEVEL_BYTES = 0x44, BLOCK_EXPONENT = 0x4c;
    private const int LEVEL_HEADER = 40, DIRECTORY_TABLE = 12, FILE_TABLE = 28, DATA_START = 36;
    private const int ROOT = 0, NONE = -1, WORD = sizeof(int), NAME_UNIT = sizeof(char), DIRECTORY_ENTRY = 24, FILE_ENTRY = 32;
    private const int SIBLING = 4, CHILD = 8, FIRST_FILE = 12, FILE_OFFSET = 8, FILE_SIZE = 16;
    private const int ONE = 1, MAX_BLOCK_EXPONENT = 31, COPY_BUFFER = 65536;
    private const int START = 0, NO_REMAINDER = 0, MIN_LENGTH = 0, MIN_EXPONENT = 0;
    private const double BYTE_UNIT = 1d;
    private const char SEPARATOR = '/';
    private readonly FileStream _card;
    private readonly Table _directories, _files;
    private readonly long _data, _dataBytes;
    public string ProductCode { get; }

    public CardAssetReader(string path)
    {
        _card = File.OpenRead(path);
        try
        {
            var region = CardRomFs.Read(_card);
            ProductCode = region.ProductCode;
            Span<byte> ivfc = stackalloc byte[IVFC_BYTES];
            _card.Position = region.Offset;
            _card.ReadExactly(ivfc);
            var exponent = _Int(ivfc, BLOCK_EXPONENT);
            if (exponent is < MIN_EXPONENT or > MAX_BLOCK_EXPONENT)
                throw new InvalidDataException("Invalid IVFC block size.");

            var block = (long)Math.ScaleB(BYTE_UNIT, exponent);
            var afterMaster = IVFC_BYTES + (long)BinaryPrimitives.ReadUInt32LittleEndian(ivfc[MASTER_BYTES..]);
            var level = (afterMaster + block - ONE) / block * block;
            var length = _Long(ivfc, LEVEL_BYTES);
            if (length < LEVEL_HEADER || level > region.Length - length)
                throw new InvalidDataException("RomFS level 3 lies outside the card partition.");

            var start = region.Offset + level;
            Span<byte> header = stackalloc byte[LEVEL_HEADER];
            _card.Position = start;
            _card.ReadExactly(header);
            var data = _Int(header, DATA_START);
            if (_Int(header, START) != LEVEL_HEADER || data < LEVEL_HEADER || data > length)
                throw new InvalidDataException("Invalid RomFS level 3 header.");

            _directories = _Table(header, DIRECTORY_TABLE, DIRECTORY_ENTRY, start, data);
            _files = _Table(header, FILE_TABLE, FILE_ENTRY, start, data);
            _data = start + data;
            _dataBytes = length - data;
        }
        catch
        {
            _card.Dispose();
            throw;
        }
    }

    public void CopyTo(string path, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        Read(path, (stream, remaining) =>
        {
            var buffer = new byte[(int)Math.Min(remaining, COPY_BUFFER)];
            var chunks = checked((int)(remaining / COPY_BUFFER + (remaining % COPY_BUFFER == NO_REMAINDER ? NO_REMAINDER : ONE)));
            return Enumerable.Range(START, chunks).Aggregate(remaining, (left, _) =>
            {
                var count = (int)Math.Min(left, buffer.Length);
                stream.ReadExactly(buffer.AsSpan(START, count));
                destination.Write(buffer, START, count);
                return left - count;
            });
        });
    }

    internal T Read<T>(string path, Func<Stream, long, T> consume)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!RecipePath.IsDiscPath(path))
            throw new InvalidDataException("Expected an absolute asset recipe path.");

        lock (_card)
        {
            var parts = path[ONE..].Split(SEPARATOR);
            var root = _At(_directories, ROOT);
            var parent = parts.SkipLast(ONE).Aggregate(root, (dir, name) => _Find(_directories, dir.ChildDirectory, dir.Offset, name));
            var file = _Find(_files, parent.ChildFile, parent.Offset, parts.Last());
            if (file.DataOffset < START || file.Size < MIN_LENGTH || file.DataOffset > _dataBytes - file.Size)
                throw new InvalidDataException("File data lies outside the RomFS.");

            _card.Position = _data + file.DataOffset;
            return consume(_card, file.Size);
        }
    }

    private Entry _Find(Table table, int first, int parent, string name)
    {
        var expected = Encoding.Unicode.GetBytes(name);
        var actual = new byte[expected.Length];
        var next = first;
        var visited = new HashSet<int>();
        var found = Enumerable.Range(START, table.Bytes / table.RecordBytes).TakeWhile(_ => next != NONE).Select(_ =>
        {
            var offset = next;
            if (!visited.Add(offset))
                throw new InvalidDataException("Cycle in RomFS sibling list.");

            Span<byte> header = stackalloc byte[FILE_ENTRY];
            _ReadHeader(table, offset, header);
            next = _Int(header, SIBLING);
            var bytes = _Int(header, table.RecordBytes - WORD);
            if (_Int(header, START) != parent || bytes < MIN_LENGTH || bytes % NAME_UNIT != NO_REMAINDER || bytes > table.Bytes - offset - table.RecordBytes)
                throw new InvalidDataException("Invalid RomFS child entry.");

            if (bytes != expected.Length)
                return (Entry?)null;

            _card.ReadExactly(actual);
            return actual.AsSpan().SequenceEqual(expected) ? _Entry(table, offset, header) : (Entry?)null;
        }).FirstOrDefault(entry => entry.HasValue);
        if (!found.HasValue && next != NONE)
            throw new InvalidDataException("Invalid RomFS sibling list.");

        return found ?? throw new FileNotFoundException("Missing RomFS entry: " + name);
    }

    private Entry _At(Table table, int offset)
    {
        Span<byte> header = stackalloc byte[FILE_ENTRY];
        _ReadHeader(table, offset, header);
        return _Entry(table, offset, header);
    }

    private void _ReadHeader(Table table, int offset, Span<byte> header)
    {
        if (offset < START || offset % WORD != NO_REMAINDER || offset > table.Bytes - table.RecordBytes)
            throw new InvalidDataException("Invalid RomFS entry offset.");

        _card.Position = table.Start + offset;
        _card.ReadExactly(header[..table.RecordBytes]);
    }

    private static Entry _Entry(Table table, int offset, ReadOnlySpan<byte> bytes) => table.RecordBytes == DIRECTORY_ENTRY
        ? new(offset, _Int(bytes, CHILD), _Int(bytes, FIRST_FILE), START, MIN_LENGTH)
        : new(offset, NONE, NONE, _Long(bytes, FILE_OFFSET), _Long(bytes, FILE_SIZE));

    private static Table _Table(ReadOnlySpan<byte> header, int field, int record, long start, int data)
    {
        var offset = _Int(header, field);
        var length = _Int(header, field + WORD);
        if (offset < LEVEL_HEADER || length < MIN_LENGTH || offset > data - length)
            throw new InvalidDataException("RomFS metadata exceeds its table boundaries.");

        return new(start + offset, length, record);
    }

    private static int _Int(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadInt32LittleEndian(bytes[offset..]);
    private static long _Long(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadInt64LittleEndian(bytes[offset..]);
    public void Dispose() => _card.Dispose();
}
