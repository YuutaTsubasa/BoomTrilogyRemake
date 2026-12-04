using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Boom.Remake.Assets.WiiU;

public readonly partial record struct WudPartition
{
    private const uint VOLUME_MAGIC = 0xcc93a4f5;
    private const int HEADER_BYTES = 0x20, VOLUME_SECTOR_SIZE = 4, FST_SIZE = 0x14, FST_SECTOR = 0x18;
    private const int AES_BYTES = 16, ROUND_UP = AES_BYTES - 1, MAX_TABLE_BYTES = 64 * 1024 * 1024;

    public WudFileTable ReadFileTable(Stream image, long partitionEnd, ReadOnlySpan<byte> key)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (!image.CanRead || !image.CanSeek || key.Length != KEY_BYTES)
            throw new ArgumentException("Expected a seekable WUD source and a 16-byte partition key.");

        if (Offset < FIRST || partitionEnd > image.Length || partitionEnd < HEADER_BYTES || Offset > partitionEnd - HEADER_BYTES)
            throw new InvalidDataException("WUD partition header lies outside the image.");

        image.Position = Offset;
        Span<byte> header = stackalloc byte[HEADER_BYTES];
        image.ReadExactly(header);
        if (BinaryPrimitives.ReadUInt32BigEndian(header) != VOLUME_MAGIC
            || BinaryPrimitives.ReadUInt32BigEndian(header[VOLUME_SECTOR_SIZE..]) != SECTOR_BYTES)
            throw new InvalidDataException("Invalid Wii U volume header.");

        var size = BinaryPrimitives.ReadUInt32BigEndian(header[FST_SIZE..]);
        if (size is < HEADER_BYTES or > MAX_TABLE_BYTES)
            throw new InvalidDataException("Invalid Wii U file table size.");

        var padded = checked((int)(size + ROUND_UP) / AES_BYTES * AES_BYTES);
        var relative = (long)BinaryPrimitives.ReadUInt32BigEndian(header[FST_SECTOR..]) * SECTOR_BYTES;
        if (relative < SECTOR_BYTES || relative > partitionEnd - Offset - padded)
            throw new InvalidDataException("Wii U file table extends beyond its partition.");

        image.Position = Offset + relative;
        var encrypted = new byte[padded];
        image.ReadExactly(encrypted);
        using var aes = Aes.Create();
        aes.SetKey(key);
        var plain = aes.DecryptCbc(encrypted, new byte[AES_BYTES], PaddingMode.None);
        return WudFileTable.Parse(plain.AsMemory(FIRST, (int)size));
    }
}
