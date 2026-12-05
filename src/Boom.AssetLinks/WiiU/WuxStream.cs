using System.Buffers.Binary;

namespace Boom.Remake.Assets.WiiU;

public sealed class WuxStream : Stream
{
    private const int HEADER_BYTES = 32, SECOND_MAGIC = 4, SECTOR_SIZE = 8, IMAGE_LENGTH = 16;
    private const int INDEX_BYTES = sizeof(uint), INDEX_PAGE_ENTRIES = 1024, FIRST_BYTE = 0, NOTHING_READ = 0;
    private const int MIN_SECTOR_BYTES = 1, MIN_IMAGE_BYTES = 1, NO_REMAINDER = 0, PARTIAL_SECTOR = 1;
    private const uint WUX_MAGIC = 0x30585557, WUX_FORMAT = 0x1099d02e;
    private readonly FileStream _file;
    private readonly long _sectors, _dataStart;
    private readonly byte[] _indexPage = new byte[INDEX_PAGE_ENTRIES * INDEX_BYTES];
    private long _pageStart = -INDEX_PAGE_ENTRIES, _position;
    public int SectorSize { get; }
    public override long Length { get; }
    public override bool CanRead => _file.CanRead;
    public override bool CanSeek => _file.CanSeek;
    public override bool CanWrite => false;

    public WuxStream(string path)
    {
        _file = File.OpenRead(path);
        try
        {
            Span<byte> header = stackalloc byte[HEADER_BYTES];
            _file.ReadExactly(header);
            if (BinaryPrimitives.ReadUInt32LittleEndian(header) != WUX_MAGIC || BinaryPrimitives.ReadUInt32LittleEndian(header[SECOND_MAGIC..]) != WUX_FORMAT)
                throw new InvalidDataException("Expected a WUX image.");

            SectorSize = BinaryPrimitives.ReadInt32LittleEndian(header[SECTOR_SIZE..]);
            Length = BinaryPrimitives.ReadInt64LittleEndian(header[IMAGE_LENGTH..]);
            if (SectorSize < MIN_SECTOR_BYTES || Length < MIN_IMAGE_BYTES)
                throw new InvalidDataException("Invalid WUX sector size or image length.");

            var complete = Math.DivRem(Length, SectorSize, out var remainder);
            _sectors = remainder == NO_REMAINDER ? complete : complete + PARTIAL_SECTOR;
            if (_sectors > (_file.Length - HEADER_BYTES) / INDEX_BYTES)
                throw new InvalidDataException("Incomplete WUX sector index.");

            var end = HEADER_BYTES + _sectors * INDEX_BYTES;
            var padding = (SectorSize - end % SectorSize) % SectorSize;
            if (padding >= _file.Length - end)
                throw new InvalidDataException("Missing WUX sector data.");

            _dataStart = end + padding;
        }
        catch
        {
            _file.Dispose();
            throw;
        }
    }

    public override long Position
    {
        get => _position;
        set
        {
            ObjectDisposedException.ThrowIf(!CanSeek, this);
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _position = value;
        }
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        var start = origin switch
        {
            SeekOrigin.Begin => FIRST_BYTE,
            SeekOrigin.Current => _position,
            SeekOrigin.End => Length,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        Position = checked(start + offset);
        return Position;
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(!CanRead, this);
        if (buffer.IsEmpty || _position >= Length)
            return NOTHING_READ;

        var sector = _position / SectorSize;
        var within = (int)(_position % SectorSize);
        var count = (int)Math.Min(Math.Min(buffer.Length, SectorSize - within), Length - _position);
        var relative = (long)_Sector(sector) * SectorSize + within;
        if (relative > _file.Length - _dataStart - count)
            throw new InvalidDataException($"WUX sector {sector} refers to missing data.");

        _file.Position = _dataStart + relative;
        _file.ReadExactly(buffer[..count]);
        _position += count;
        return count;
    }

    private uint _Sector(long sector)
    {
        var first = sector - sector % INDEX_PAGE_ENTRIES;
        if (first != _pageStart)
        {
            _file.Position = HEADER_BYTES + first * INDEX_BYTES;
            var entries = (int)Math.Min(_sectors - first, INDEX_PAGE_ENTRIES);
            _file.ReadExactly(_indexPage.AsSpan(FIRST_BYTE, entries * INDEX_BYTES));
            _pageStart = first;
        }

        return BinaryPrimitives.ReadUInt32LittleEndian(_indexPage.AsSpan((int)(sector - first) * INDEX_BYTES));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _file.Dispose();
        base.Dispose(disposing);
    }

    public override void Flush() { }
    public override void SetLength(long value) => _file.SetLength(value);
    public override void Write(byte[] buffer, int offset, int count) => _file.Write(buffer, offset, count);
}
