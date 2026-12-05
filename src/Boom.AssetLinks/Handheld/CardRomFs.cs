using System.Buffers.Binary;
using System.Text;

namespace Boom.Remake.Assets.Handheld;

public readonly record struct CardRomFs(string ProductCode, long Offset, long Length)
{
    [Flags]
    private enum PartitionFlags : byte { NoRomFs = 2, NoCrypto = 4 }
    private const int HEADER = 512, MEDIA_UNIT = 512, MAGIC = 0x100, PARTITION = 0x120, WORD = sizeof(uint);
    private const int PRODUCT = 0x150, PRODUCT_BYTES = 16, UNIT_EXPONENT = 0x18e, FLAGS = 0x18f, ROMFS = 0x1b0;
    private const int FIRST_BYTE = 0;
    private const byte STANDARD_UNIT = 0;
    private const uint NCSD = 0x4453434e, NCCH = 0x4843434e, IVFC = 0x43465649;

    public static CardRomFs Read(Stream card)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (!card.CanRead || !card.CanSeek)
            throw new ArgumentException("Expected a readable, seekable card image.", nameof(card));

        Span<byte> header = stackalloc byte[HEADER];
        card.Position = FIRST_BYTE;
        card.ReadExactly(header);
        if (_Word(header, MAGIC) != NCSD)
            throw new InvalidDataException("Missing NCSD card header.");

        if (header[UNIT_EXPONENT] != STANDARD_UNIT)
            throw new InvalidDataException("Expected a standard NCSD card with 512-byte media units.");

        var start = _Bytes(header, PARTITION);
        var length = _Bytes(header, PARTITION + WORD);
        if (start < HEADER || length < HEADER || start > card.Length - length)
            throw new InvalidDataException("Game partition lies outside the card image.");

        card.Position = start;
        card.ReadExactly(header);
        if (_Word(header, MAGIC) != NCCH || header[UNIT_EXPONENT] != STANDARD_UNIT)
            throw new InvalidDataException("Expected a standard NCCH game partition with 512-byte media units.");

        var flags = (PartitionFlags)header[FLAGS];
        if (!flags.HasFlag(PartitionFlags.NoCrypto) || flags.HasFlag(PartitionFlags.NoRomFs))
            throw new InvalidDataException("Expected a decrypted game partition containing a RomFS.");

        var relative = _Bytes(header, ROMFS);
        var bytes = _Bytes(header, ROMFS + WORD);
        if (relative < HEADER || bytes < WORD || relative > length - bytes)
            throw new InvalidDataException("RomFS lies outside the game partition.");

        var code = Encoding.ASCII.GetString(header.Slice(PRODUCT, PRODUCT_BYTES)).TrimEnd(char.MinValue);
        var offset = start + relative;
        card.Position = offset;
        card.ReadExactly(header[..WORD]);
        if (_Word(header, FIRST_BYTE) != IVFC)
            throw new InvalidDataException("Missing IVFC header at the RomFS offset.");

        return new(code, offset, bytes);
    }

    private static long _Bytes(ReadOnlySpan<byte> header, int at) => (long)_Word(header, at) * MEDIA_UNIT;
    private static uint _Word(ReadOnlySpan<byte> header, int at) => BinaryPrimitives.ReadUInt32LittleEndian(header[at..]);
}
