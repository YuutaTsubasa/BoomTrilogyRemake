using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Boom.Remake.Assets.WiiU;

public readonly partial record struct WudPartition(string Name, long Offset)
{
    private const int TABLE_START = 0x18000, SECTOR_BYTES = 0x8000, KEY_BYTES = 16, COUNT = 0x1c;
    private const int ENTRIES = 0x800, ENTRY_BYTES = 0x80, NAME_BYTES = 0x1f, SECTOR_FIELD = 0x20;
    private const int FIRST = 0, MIN_COUNT = 1;
    private const uint TABLE_MAGIC = 0xcca6e67b;

    internal long End(IEnumerable<WudPartition> partitions, long imageLength)
    {
        var offset = Offset;
        return partitions.Where(part => part.Offset > offset).Select(part => part.Offset).DefaultIfEmpty(imageLength).Min();
    }

    public static WudPartition[] Read(Stream image, ReadOnlySpan<byte> discKey)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (discKey.Length != KEY_BYTES || !image.CanSeek || !image.CanRead)
            throw new ArgumentException("Expected a seekable WUD source and a 16-byte disc key.");

        image.Position = TABLE_START;
        var ciphertext = new byte[SECTOR_BYTES];
        image.ReadExactly(ciphertext);
        using var aes = Aes.Create();
        aes.SetKey(discKey);
        var table = aes.DecryptCbc(ciphertext, new byte[KEY_BYTES], PaddingMode.None);
        if (BinaryPrimitives.ReadUInt32BigEndian(table) != TABLE_MAGIC)
            throw new InvalidDataException("The disc key or WUD partition table is incorrect.");

        var count = BinaryPrimitives.ReadInt32BigEndian(table.AsSpan(COUNT));
        if (count is < MIN_COUNT or > (SECTOR_BYTES - ENTRIES) / ENTRY_BYTES)
            throw new InvalidDataException("Invalid number of WUD partition entries.");

        return Enumerable.Range(FIRST, count).Select(i =>
        {
            var entry = table.AsSpan(ENTRIES + i * ENTRY_BYTES, ENTRY_BYTES);
            var name = Encoding.ASCII.GetString(entry[..NAME_BYTES]).TrimEnd(char.MinValue);
            var offset = (long)BinaryPrimitives.ReadUInt32BigEndian(entry[SECTOR_FIELD..]) * SECTOR_BYTES;
            if (name.Length == FIRST || offset < TABLE_START + SECTOR_BYTES || offset > image.Length - SECTOR_BYTES)
                throw new InvalidDataException($"Invalid WUD partition entry {i}.");

            return new WudPartition(name, offset);
        }).ToArray();
    }
}
