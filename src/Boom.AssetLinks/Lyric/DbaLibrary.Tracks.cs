using System.Buffers.Binary;
using System.Numerics;
using Boom.Remake.IO;

namespace Boom.Remake.Assets.Lyric;

public sealed partial class DbaLibrary
{
    private const int BYTE_WIDTH = 1, FINAL_FRAME_WORD = 1, POPULATION_WORD = 2, INCLUSIVE_END = 1, BIT_WIDTH = 1;
    private const int X_COMPONENT = 0, Y_COMPONENT = 1, Z_COMPONENT = 2, POSITION_COMPONENTS = 3;
    private const float UNIT_LENGTH = 1f;
    private const int TIME16 = 1, TIME8 = 2, BITSET = 6, VEC3 = 2, QUAT48 = 5, QUAT64 = 8;
    private const int HALF_BITS = 16, BIT_HEADER = 3, QUAT_SELECTOR = 2, QUAT15 = 15, QUAT20 = 20, QUAT21 = 21;
    private const int PACK48 = 6, PACK64 = 8, LOW48_SELECTOR = 46, LOW64_SELECTOR = 62;
    private const float RANGE = 0.707106781186f, SCALE15 = 23170f, SCALE20 = 741454f, SCALE21 = 1482909f;
    private const ulong HIGH_HALF = 65536UL, HIGH_WORD = 4294967296UL;

    private ReadOnlyMemory<byte> _Bytes(Track track, int stride)
    {
        var length = track.Count * stride;
        if (track.Offset < FIRST || track.Offset > _storage.Length - length)
            throw new InvalidDataException("Animation track exceeds Wii U database storage.");

        return _storage.Slice(track.Offset, length);
    }

    private int[] _Frames(Track track)
    {
        if (track.Format == TIME8)
            return _Bytes(track, BYTE_WIDTH).ToArray().Select(b => (int)b).ToArray();

        var data = _Bytes(track, HALF);
        if (track.Format == TIME16)
            return Enumerable.Range(FIRST, track.Count).Select(UShort).ToArray();

        if (track.Format != BITSET || track.Count < BIT_HEADER)
            throw new InvalidDataException($"Unsupported Wii U animation time format {track.Format}.");

        var first = UShort(FIRST);
        var last = UShort(FINAL_FRAME_WORD);
        var length = last - first + INCLUSIVE_END;
        if (length <= EMPTY || length > (track.Count - BIT_HEADER) * HALF_BITS)
            throw new InvalidDataException("Invalid Wii U animation frame bitset.");

        var frames = Enumerable.Range(FIRST, length).Where(bit =>
            BitHelper.Field((uint)UShort(BIT_HEADER + bit / HALF_BITS), bit % HALF_BITS, BIT_WIDTH) != EMPTY).Select(bit => first + bit).ToArray();
        if (frames.Length != UShort(POPULATION_WORD))
            throw new InvalidDataException("Invalid Wii U animation bitset population.");

        return frames;

        int UShort(int i) => BinaryPrimitives.ReadUInt16BigEndian(data.Span[(i * HALF)..]);
    }

    private Vector4[] _Values(Track track, bool rotation)
    {
        var stride = (rotation, track.Format) switch
        {
            (false, VEC3) => POSITION_COMPONENTS * WORD,
            (true, QUAT48) => PACK48,
            (true, QUAT64) => PACK64,
            _ => throw new InvalidDataException($"Unsupported Wii U animation value format {track.Format}.")
        };
        var data = _Bytes(track, stride);
        return Enumerable.Range(FIRST, track.Count).Select(i => Read(data.Span.Slice(i * stride, stride))).ToArray();

        Vector4 Read(ReadOnlySpan<byte> key)
        {
            if (!rotation)
                return new(BinaryPrimitives.ReadSingleBigEndian(key), BinaryPrimitives.ReadSingleBigEndian(key[WORD..]),
                    BinaryPrimitives.ReadSingleBigEndian(key[(Z_COMPONENT * WORD)..]), EMPTY);

            var shortForm = track.Format == QUAT48;
            var packed = shortForm
                ? BinaryPrimitives.ReadUInt16BigEndian(key) + HIGH_HALF * BinaryPrimitives.ReadUInt16BigEndian(key[HALF..])
                    + HIGH_WORD * BinaryPrimitives.ReadUInt16BigEndian(key[(Z_COMPONENT * HALF)..])
                : BinaryPrimitives.ReadUInt32BigEndian(key) + HIGH_WORD * BinaryPrimitives.ReadUInt32BigEndian(key[WORD..]);
            var bits = shortForm ? QUAT15 : QUAT21;
            var scale = shortForm ? SCALE15 : SCALE21;
            var a = BitHelper.Field(packed, FIRST, bits) / scale - RANGE;
            var b = BitHelper.Field(packed, bits, bits) / scale - RANGE;
            var c = BitHelper.Field(packed, Z_COMPONENT * bits, shortForm ? QUAT15 : QUAT20) / (shortForm ? SCALE15 : SCALE20) - RANGE;
            var d = MathF.Sqrt(Math.Max(EMPTY, UNIT_LENGTH - a * a - b * b - c * c));
            return BitHelper.Field(packed, shortForm ? LOW48_SELECTOR : LOW64_SELECTOR, QUAT_SELECTOR) switch
            {
                X_COMPONENT => new(d, a, b, c),
                Y_COMPONENT => new(a, d, b, c),
                Z_COMPONENT => new(a, b, d, c),
                _ => new(a, b, c, d)
            };
        }
    }
}
