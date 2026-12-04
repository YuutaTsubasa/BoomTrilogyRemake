using System.Buffers.Binary;

namespace Boom.Remake.Display.Scene;

public enum BlockFormat { Bc1, Bc2, Bc3 }

public readonly record struct DdsLevel(int Width, int Height, int Offset, int Length);

public readonly record struct DdsImage(BlockFormat Format, int Width, int Height, DdsLevel[] Levels, ReadOnlyMemory<byte> Bytes)
{
    private const int MAGIC = 0x20534444, HEADER = 128, HEIGHT_AT = 12, WIDTH_AT = 16, MIPS_AT = 28, FOURCC_AT = 84;
    private const int DXT1 = 0x31545844, DXT3 = 0x33545844, DXT5 = 0x35545844;
    private const int BLOCK = 4, BLOCK_ROUNDING = BLOCK - 1, SMALL_BLOCK = 8, LARGE_BLOCK = 16, ONE = 1, HALF = 2, FIRST = 0;

    public static DdsImage Read(ReadOnlyMemory<byte> bytes)
    {
        var span = bytes.Span;
        if (span.Length < HEADER || BinaryPrimitives.ReadInt32LittleEndian(span) != MAGIC)
            throw new InvalidDataException("Expected a DDS texture.");

        var width = BinaryPrimitives.ReadInt32LittleEndian(span[WIDTH_AT..]);
        var height = BinaryPrimitives.ReadInt32LittleEndian(span[HEIGHT_AT..]);
        var mips = Math.Max(ONE, BinaryPrimitives.ReadInt32LittleEndian(span[MIPS_AT..]));
        var format = BinaryPrimitives.ReadInt32LittleEndian(span[FOURCC_AT..]) switch
        {
            DXT1 => BlockFormat.Bc1,
            DXT3 => BlockFormat.Bc2,
            DXT5 => BlockFormat.Bc3,
            _ => throw new InvalidDataException("Unsupported DDS pixel format.")
        };
        if (width <= FIRST || height <= FIRST)
            throw new InvalidDataException("Invalid DDS dimensions.");

        var blockBytes = format == BlockFormat.Bc1 ? SMALL_BLOCK : LARGE_BLOCK;
        var available = span.Length;
        var levels = Enumerable.Range(FIRST, mips).Aggregate(new List<DdsLevel>(), (list, _) =>
        {
            var previous = list.Count == FIRST ? new DdsLevel(width * HALF, height * HALF, HEADER, FIRST) : list[^ONE];
            var w = Math.Max(ONE, previous.Width / HALF);
            var h = Math.Max(ONE, previous.Height / HALF);
            var length = checked((w + BLOCK_ROUNDING) / BLOCK * ((h + BLOCK_ROUNDING) / BLOCK) * blockBytes);
            var level = new DdsLevel(w, h, previous.Offset + previous.Length, length);
            if (level.Offset + level.Length <= available && (w >= BLOCK && h >= BLOCK || list.Count == FIRST))
                list.Add(level);
            return list;
        }).ToArray();
        if (levels.Length == FIRST)
            throw new InvalidDataException("Truncated DDS texture.");

        return new(format, width, height, levels, bytes);
    }
}
