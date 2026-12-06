using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.Intrinsics;
using System.Text;

namespace Boom.Remake.Assets;

public readonly record struct YuvPlaneLayout(int RowStride, int PixelStride);

public readonly record struct YuvCropRect(int Left, int Top, int Width, int Height);

public static class Yuv420PlanarPacker
{
    private const int ZERO = 0, ONE = 1, PAIR = 2, SIMD_BYTES = 16, SIMD_PIXELS = 8;
    private const string HEADER_LIMITED = "YUV4MPEG2 W{0} H{1} F{2}:{3} C420\n";
    private const string HEADER_FULL = "YUV4MPEG2 W{0} H{1} F{2}:{3} C420 XCOLORRANGE=FULL\n";
    private static readonly byte[] FRAME_MARKER = "FRAME\n"u8.ToArray();
    private static readonly Vector128<byte> EVEN_BYTES = Vector128.Create(
        Enumerable.Range(ZERO, SIMD_BYTES).Select(i => i < SIMD_PIXELS ? (byte)(i * PAIR) : (byte)ZERO).ToArray());

    public static ReadOnlySpan<byte> FrameMarker => FRAME_MARKER;

    public static int PackedByteCount(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var chromaWidth = width / PAIR + width % PAIR;
        var chromaHeight = height / PAIR + height % PAIR;
        return checked(width * height + PAIR * chromaWidth * chromaHeight);
    }

    public static byte[] Header(int width, int height, int frameRateNumerator, int frameRateDenominator, bool fullRange = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frameRateNumerator);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frameRateDenominator);
        var template = fullRange ? HEADER_FULL : HEADER_LIMITED;
        return Encoding.ASCII.GetBytes(string.Format(CultureInfo.InvariantCulture, template, width, height, frameRateNumerator, frameRateDenominator));
    }

    public static void Pack(
        YuvCropRect crop,
        ReadOnlySpan<byte> yPlane,
        YuvPlaneLayout yLayout,
        ReadOnlySpan<byte> uPlane,
        YuvPlaneLayout uLayout,
        ReadOnlySpan<byte> vPlane,
        YuvPlaneLayout vLayout,
        Span<byte> destination)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(crop.Left);
        ArgumentOutOfRangeException.ThrowIfNegative(crop.Top);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(crop.Width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(crop.Height);

        var chromaLeft = crop.Left / PAIR;
        var chromaTop = crop.Top / PAIR;
        var chromaWidth = crop.Width / PAIR + crop.Width % PAIR;
        var chromaHeight = crop.Height / PAIR + crop.Height % PAIR;
        var lumaBytes = checked(crop.Width * crop.Height);
        var chromaBytes = checked(chromaWidth * chromaHeight);
        var totalBytes = checked(lumaBytes + PAIR * chromaBytes);
        if (destination.Length < totalBytes)
            throw new ArgumentException("Destination buffer is too small for the packed YUV420 frame.", nameof(destination));

        _ValidatePlane(yPlane, crop.Left, crop.Top, crop.Width, crop.Height, yLayout, nameof(yPlane));
        _ValidatePlane(uPlane, chromaLeft, chromaTop, chromaWidth, chromaHeight, uLayout, nameof(uPlane));
        _ValidatePlane(vPlane, chromaLeft, chromaTop, chromaWidth, chromaHeight, vLayout, nameof(vPlane));

        _CopyRows(yPlane, crop.Left, crop.Top, crop.Width, ZERO, crop.Height, yLayout, destination[..lumaBytes]);
        _CopyRows(uPlane, chromaLeft, chromaTop, chromaWidth, ZERO, chromaHeight, uLayout, destination.Slice(lumaBytes, chromaBytes));
        _CopyRows(vPlane, chromaLeft, chromaTop, chromaWidth, ZERO, chromaHeight, vLayout, destination.Slice(lumaBytes + chromaBytes, chromaBytes));
    }

    private static void _ValidatePlane(ReadOnlySpan<byte> source, int startX, int startY, int width, int height, YuvPlaneLayout layout, string paramName)
    {
        if (layout.PixelStride < ONE || layout.RowStride < (long)width * layout.PixelStride)
            throw new ArgumentException("YUV plane strides must have a positive pixel stride and row stride covering each row.", paramName);

        var lastIndex = (long)(startY + height - ONE) * layout.RowStride + (long)(startX + width - ONE) * layout.PixelStride;
        if (lastIndex >= source.Length)
            throw new ArgumentException("YUV plane buffer is smaller than required by the crop rectangle and strides.", paramName);
    }

    private static void _CopyRows(
        ReadOnlySpan<byte> source,
        int startX,
        int startY,
        int width,
        int row,
        int count,
        YuvPlaneLayout layout,
        Span<byte> destination)
    {
        if (count <= ZERO)
            return;

        if (count == ONE)
        {
            var srcOffset = (startY + row) * layout.RowStride + startX * layout.PixelStride;
            var dstRow = destination.Slice(row * width, width);
            if (layout.PixelStride == ONE)
                source.Slice(srcOffset, width).CopyTo(dstRow);
            else if (layout.PixelStride == PAIR && BitConverter.IsLittleEndian && Vector128.IsHardwareAccelerated)
                _CopyInterleavedPairs(source[srcOffset..], width, dstRow);
            else
                _CopyStridedRow(source[srcOffset..], layout.PixelStride, ZERO, width, dstRow);

            return;
        }

        var half = count / PAIR;
        _CopyRows(source, startX, startY, width, row, half, layout, destination);
        _CopyRows(source, startX, startY, width, row + half, count - half, layout, destination);
    }

    private static void _CopyInterleavedPairs(ReadOnlySpan<byte> source, int width, Span<byte> destination)
    {
        var chunks = Math.Min(width / SIMD_PIXELS, source.Length / SIMD_BYTES);
        if (chunks > ZERO)
            _CopySimdChunks(source, ZERO, chunks, destination);

        var copied = chunks * SIMD_PIXELS;
        if (copied >= width)
            return;

        _CopyStridedRow(source[(copied * PAIR)..], PAIR, ZERO, width - copied, destination[copied..]);
    }

    private static void _CopySimdChunks(ReadOnlySpan<byte> source, int chunk, int count, Span<byte> destination)
    {
        if (count <= ZERO)
            return;

        if (count == ONE)
        {
            var vector = Vector128.Create(source.Slice(chunk * SIMD_BYTES, SIMD_BYTES));
            var packed = Vector128.Shuffle(vector, EVEN_BYTES);
            BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(chunk * SIMD_PIXELS, SIMD_PIXELS), packed.AsUInt64().ToScalar());
            return;
        }

        var half = count / PAIR;
        _CopySimdChunks(source, chunk, half, destination);
        _CopySimdChunks(source, chunk + half, count - half, destination);
    }

    private static void _CopyStridedRow(ReadOnlySpan<byte> source, int pixelStride, int column, int count, Span<byte> destination)
    {
        if (count <= ZERO)
            return;

        if (count == ONE)
        {
            destination[column] = source[column * pixelStride];
            return;
        }

        var half = count / PAIR;
        _CopyStridedRow(source, pixelStride, column, half, destination);
        _CopyStridedRow(source, pixelStride, column + half, count - half, destination);
    }
}
