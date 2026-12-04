using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Assets;

internal static class CryCollisionStreams
{
    private const int POSITIONS = 28, INDICES = 48, SUBSETS = 20, DEFAULT_SLOT = -1, HEADER = 24, COUNT = 8, STRIDE = 12;
    private const int FIRST = 0, TRIANGLE = 3, SUBSET_HEADER = 16, SUBSET_SIZE = 36, MATERIAL = 16, WORD = sizeof(int), HALF = sizeof(ushort);

    public static CryCollisionShape Read(IReadOnlyDictionary<int, CryModelChunk> chunks, CryModelChunk mesh)
    {
        var positions = chunks.GetValueOrDefault(mesh.Int(POSITIONS)) ?? throw new InvalidDataException("Missing shared collision positions.");
        var indices = chunks.GetValueOrDefault(mesh.Int(INDICES)) ?? throw new InvalidDataException("Missing shared collision indices.");
        if (positions.Data.Length < HEADER || indices.Data.Length < HEADER)
            throw new InvalidDataException("Truncated shared collision streams.");

        var stride = indices.Int(STRIDE);
        if (positions.Int(STRIDE) != CryPhysicsData.VECTOR_BYTES || stride is not (HALF or WORD))
            throw new InvalidDataException("Unsupported shared model stream width.");

        var vertices = Enumerable.Range(FIRST, _Count(positions, CryPhysicsData.VECTOR_BYTES)).Select(index =>
        {
            var offset = HEADER + index * CryPhysicsData.VECTOR_BYTES;
            return new Vector3(positions.Float(offset), positions.Float(offset + WORD), positions.Float(offset + WORD + WORD));
        }).ToImmutableArray();
        var elements = Enumerable.Range(FIRST, _Count(indices, stride)).Select(index => stride == HALF
            ? indices.UInt16(HEADER + index * stride) : indices.Int(HEADER + index * stride)).ToImmutableArray();
        var source = new CryCollisionShape(vertices, elements);
        if (!chunks.TryGetValue(mesh.Int(SUBSETS), out var subsets))
            return source;

        if (subsets.Data.Length < SUBSET_HEADER)
            throw new InvalidDataException("Truncated shared mesh subset header.");

        var slots = new int[elements.Length / TRIANGLE];
        Array.Fill(slots, DEFAULT_SLOT);
        var ranges = subsets.Int(WORD);
        if (ranges < FIRST || ranges > (subsets.Data.Length - SUBSET_HEADER) / SUBSET_SIZE)
            throw new InvalidDataException("Invalid shared mesh subsets.");

        Array.ForEach(Enumerable.Range(FIRST, ranges).ToArray(), index =>
        {
            var offset = SUBSET_HEADER + index * SUBSET_SIZE;
            var start = subsets.Int(offset);
            var count = subsets.Int(offset + WORD);
            if (start < FIRST || count < FIRST || start > elements.Length - count || start % TRIANGLE != FIRST || count % TRIANGLE != FIRST)
                throw new InvalidDataException("Shared mesh subset is out of range.");

            Array.Fill(slots, subsets.Int(offset + MATERIAL), start / TRIANGLE, count / TRIANGLE);
        });
        return source with { FaceSlots = [..slots] };
    }

    private static int _Count(CryModelChunk stream, int stride)
    {
        var count = stream.Int(COUNT);
        return count >= FIRST && count <= (stream.Data.Length - HEADER) / stride ? count : throw new InvalidDataException("Invalid shared collision stream count.");
    }
}
