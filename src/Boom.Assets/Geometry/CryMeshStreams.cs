using System.Numerics;

namespace Boom.Remake.Assets;

internal static class CryMeshStreams
{
    public readonly record struct Subset(int Start, int Count, int Material);
    public const int POSITIONS = 28, NORMALS = 32, UV = 36, INDICES = 48, SUBSETS = 20;
    public const int HEADER = 24, COUNT = 8, STRIDE = 12, VECTOR = 12;
    private const int FIRST = 0, TRIANGLE = 3, SUBSET_HEADER = 16, SUBSET_SIZE = 36, MATERIAL = 16, WORD = sizeof(int), HALF = sizeof(ushort);

    private const int NODE_MATRIX = 84, X = 0, Y = 1, Z = 2, ROW = 4, THIRD_ROW = 8, TRANSLATION = 12, USED_COMPONENTS = 15, COMPONENT = sizeof(float);
    private const float CM_TO_METRES = .01f, AFFINE_W = 1f, BASIS_W = 0f;

    internal static Matrix4x4 NodeTransform(CryModelChunk node)
    {
        if (node.Data.Length < NODE_MATRIX + USED_COMPONENTS * COMPONENT)
            throw new InvalidDataException("Truncated node transform.");

        float At(int component) => node.Float(NODE_MATRIX + component * COMPONENT);
        return new(At(X), At(Y), At(Z), BASIS_W, At(ROW), At(ROW + Y), At(ROW + Z), BASIS_W, At(THIRD_ROW), At(THIRD_ROW + Y), At(THIRD_ROW + Z), BASIS_W,
            At(TRANSLATION) * CM_TO_METRES, At(TRANSLATION + Y) * CM_TO_METRES, At(TRANSLATION + Z) * CM_TO_METRES, AFFINE_W);
    }

    public static Vector3[] Vectors(CryModelChunk stream) => _Read(stream, VECTOR, at => new Vector3(
        stream.Float(at), stream.Float(at + WORD), stream.Float(at + WORD + WORD)));

    public static Vector2[] Coordinates(CryModelChunk stream)
    {
        if (stream.Data.Length < HEADER || stream.Int(STRIDE) < WORD + WORD)
            throw new InvalidDataException("Truncated CryEngine texture coordinates.");

        return _Read(stream, stream.Int(STRIDE), at => new Vector2(stream.Float(at), stream.Float(at + WORD)));
    }

    public static int[] Elements(CryModelChunk stream)
    {
        if (stream.Data.Length < HEADER || stream.Int(STRIDE) is not (HALF or WORD))
            throw new InvalidDataException("Unsupported CryEngine index stream.");

        var stride = stream.Int(STRIDE);
        return _Read(stream, stride, at => stride == HALF ? stream.UInt16(at) : stream.Int(at));
    }

    public static Subset[] Ranges(CryModelChunk subsets, int elements)
    {
        if (subsets.Data.Length < SUBSET_HEADER)
            throw new InvalidDataException("Truncated CryEngine subset header.");

        var ranges = subsets.Int(WORD);
        if (ranges < FIRST || ranges > (subsets.Data.Length - SUBSET_HEADER) / SUBSET_SIZE)
            throw new InvalidDataException("Invalid CryEngine mesh subsets.");

        return Enumerable.Range(FIRST, ranges).Select(index =>
        {
            var offset = SUBSET_HEADER + index * SUBSET_SIZE;
            var start = subsets.Int(offset);
            var count = subsets.Int(offset + WORD);
            if (start < FIRST || count < FIRST || start > elements - count || start % TRIANGLE != FIRST || count % TRIANGLE != FIRST)
                throw new InvalidDataException("CryEngine mesh subset is out of range.");

            return new Subset(start, count, subsets.Int(offset + MATERIAL));
        }).ToArray();
    }

    private static T[] _Read<T>(CryModelChunk stream, int stride, Func<int, T> read)
    {
        if (stream.Data.Length < HEADER || stream.Int(STRIDE) != stride)
            throw new InvalidDataException("Unexpected CryEngine stream width.");

        var count = stream.Int(COUNT);
        if (count < FIRST || count > (stream.Data.Length - HEADER) / stride)
            throw new InvalidDataException("Invalid CryEngine stream count.");

        return Enumerable.Range(FIRST, count).Select(i => read(HEADER + i * stride)).ToArray();
    }
}
