using System.Buffers.Binary;

namespace Boom.Remake.Images;

public static class CtpkTexture
{
    private enum Format : uint { Rgba8 = 0, Etc1 = 12, Etc1A4 = 13 }
    private const int HEADER = 64, VERSION = 4, COUNT = 6, DATA = 8, DATA_LENGTH = 12;
    private const int ENTRY_LENGTH = 36, ENTRY_OFFSET = 40, FORMAT = 44, WIDTH = 48, HEIGHT = 50, MIPS = 52;
    private const int SUPPORTED_VERSION = 1, SINGLE_TEXTURE = 1, NO_MIPS = 0, MAX_DIMENSION = 4096;
    private const int START = 0, TILE = 8, TILE_PIXELS = TILE * TILE, COMPONENTS = 4, NO_REMAINDER = 0;
    private const int RED = 0, GREEN = 1, BLUE = 2, ALPHA = 3, Y_WEIGHT = 2;
    private const int ABGR_ALPHA = 0, ABGR_BLUE = 1, ABGR_GREEN = 2, ABGR_RED = 3;
    private static readonly byte[] MAGIC = "CTPK"u8.ToArray();
    private static readonly int[] PIXELS = Enumerable.Range(START, TILE_PIXELS).ToArray();
    private static readonly int[] MORTON_X = [0, 1, 4, 5, 16, 17, 20, 21];

    public static RgbaImage Decode(ReadOnlyMemory<byte> file) =>
        _Decode(file.Length, file[..Math.Min(file.Length, HEADER)], (offset, count) => file.Slice((int)offset, count));

    public static RgbaImage Decode(Stream source, long length)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead || !source.CanSeek)
            throw new ArgumentException("The CTPK region requires a readable, seekable stream.", nameof(source));

        var start = source.Position;
        if (length < HEADER || start > source.Length - length)
            throw new InvalidDataException("CTPK region exceeds the source stream.");

        return _Decode(length, Read(START, HEADER), Read);

        ReadOnlyMemory<byte> Read(long offset, int count)
        {
            source.Position = start + offset;
            var bytes = new byte[count];
            source.ReadExactly(bytes);
            return bytes;
        }
    }

    private static RgbaImage _Decode(long length, ReadOnlyMemory<byte> fields, Func<long, int, ReadOnlyMemory<byte>> read)
    {
        var header = fields.Span;
        if (length < HEADER || !header.StartsWith(MAGIC) || Half(VERSION) != SUPPORTED_VERSION || Half(COUNT) != SINGLE_TEXTURE)
            throw new InvalidDataException("Expected a single-image CTPK version 1 texture.");

        var format = (Format)Word(FORMAT);
        var width = Half(WIDTH);
        var height = Half(HEIGHT);
        if (width == START || height == START || width > MAX_DIMENSION || height > MAX_DIMENSION
            || width % TILE != NO_REMAINDER || height % TILE != NO_REMAINDER || header[MIPS] == NO_MIPS)
            throw new InvalidDataException("Unsupported CTPK image dimensions or mip level count.");

        var tileBytes = format switch
        {
            Format.Rgba8 => TILE_PIXELS * COMPONENTS,
            Format.Etc1 => Etc1Tile.COLOR_BYTES,
            Format.Etc1A4 => Etc1Tile.ALPHA_COLOR_BYTES,
            _ => throw new InvalidDataException($"Unsupported CTPK pixel format {(uint)format}.")
        };
        var columns = width / TILE;
        var tiles = columns * (height / TILE);
        var area = Word(DATA);
        var areaBytes = Word(DATA_LENGTH);
        var entry = Word(ENTRY_OFFSET);
        var entryBytes = Word(ENTRY_LENGTH);
        var required = tiles * tileBytes;
        if (area < HEADER || (long)area + areaBytes > length || (long)entry + entryBytes > areaBytes || required > entryBytes)
            throw new InvalidDataException("CTPK texels exceed the declared data range.");

        var pixels = read((long)area + entry, required);
        var rgba = new byte[width * height * COMPONENTS];
        Array.ForEach(Enumerable.Range(START, tiles).ToArray(), tile =>
        {
            var x = tile % columns * TILE;
            var y = tile / columns * TILE;
            var origin = (y * width + x) * COMPONENTS;
            var input = pixels.Slice(tile * tileBytes, tileBytes);
            if (format == Format.Rgba8)
                _Rgba(input, rgba, origin, width * COMPONENTS);
            else
                Etc1Tile.Decode(input, format == Format.Etc1A4, rgba, origin, width * COMPONENTS);
        });
        return new(width, height, rgba);

        ushort Half(int field) => BinaryPrimitives.ReadUInt16LittleEndian(fields.Span[field..]);
        uint Word(int field) => BinaryPrimitives.ReadUInt32LittleEndian(fields.Span[field..]);
    }

    private static void _Rgba(ReadOnlyMemory<byte> tile, byte[] rgba, int origin, int stride) =>
        Array.ForEach(PIXELS, pixel =>
        {
            var x = pixel % TILE;
            var y = pixel / TILE;
            var source = (MORTON_X[x] + Y_WEIGHT * MORTON_X[y]) * COMPONENTS;
            var target = origin + y * stride + x * COMPONENTS;
            var abgr = tile.Span[source..];
            rgba[target + RED] = abgr[ABGR_RED];
            rgba[target + GREEN] = abgr[ABGR_GREEN];
            rgba[target + BLUE] = abgr[ABGR_BLUE];
            rgba[target + ALPHA] = abgr[ABGR_ALPHA];
        });
}
