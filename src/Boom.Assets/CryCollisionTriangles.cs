using System.Collections.Immutable;

namespace Boom.Remake.Assets;

internal static class CryCollisionTriangles
{
    [Flags]
    private enum MeshFlags : uint { Shared = 1u, Serialized = 0x00400000u }
    private const int FACES = 100, FLAGS = 108, MAPS = 112, FIRST = 0, CORNERS = 3, BYTE = sizeof(byte), HALF = sizeof(ushort);

    public static CryCollisionShape Read(CryPhysicsData data, Func<CryCollisionShape> sharedMesh)
    {
        var vertexCount = data.Int(CryPhysicsData.PAYLOAD);
        var faceCount = data.Int(FACES);
        if (vertexCount < FIRST || faceCount < FIRST || faceCount > int.MaxValue / CORNERS)
            throw new InvalidDataException("Invalid physics vertex or face count.");

        var flags = (MeshFlags)unchecked((uint)data.Int(FLAGS));
        var offset = MAPS;
        var mapping = Map(vertexCount);
        var foreign = Map(faceCount);
        var indexed = foreign != null && !flags.HasFlag(MeshFlags.Serialized);
        CryCollisionShape? external = indexed || flags.HasFlag(MeshFlags.Shared) ? sharedMesh() : null;
        var indexCount = faceCount * CORNERS;
        var indexAt = external == null ? _End(data, offset, vertexCount, CryPhysicsData.VECTOR_BYTES) : offset;
        var slotsAt = indexed ? indexAt : _End(data, indexAt, indexCount, HALF);
        if (external is {} shared && shared.Vertices.Length < vertexCount)
            throw new InvalidDataException("Missing shared physics vertices.");

        var vertices = external?.Vertices ?? Enumerable.Range(FIRST, vertexCount).Select(i => data.Vector(offset + i * CryPhysicsData.VECTOR_BYTES)).ToImmutableArray();
        var elements = Enumerable.Range(FIRST, indexCount).Select(i =>
        {
            var index = indexed ? At(external!.Value.Indices, foreign![i / CORNERS] * CORNERS + i % CORNERS) : data.Short(indexAt + i * HALF);
            return mapping == null ? index : At(mapping, index);
        }).ToImmutableArray();
        if (elements.Any(index => (uint)index >= vertices.Length))
            throw new InvalidDataException("Physics index outside the vertex stream.");

        var shape = new CryCollisionShape(vertices, elements);
        if (indexed)
            return external!.Value.FaceSlots is {} slots ? shape with { FaceSlots = [..foreign!.Select(index => At(slots, index))] } : shape;

        if (data.Byte(slotsAt) == FIRST)
            return shape;

        var slotStart = slotsAt + BYTE;
        _End(data, slotStart, faceCount, BYTE);
        return shape with { FaceSlots = [..Enumerable.Range(FIRST, faceCount).Select(i => data.Byte(slotStart + i) == byte.MaxValue ? data.DefaultSlot : data.Byte(slotStart + i))] };

        int[]? Map(int length)
        {
            if (data.Byte(offset++) == FIRST)
                return null;

            var start = offset;
            offset = _End(data, start, length, HALF);
            return Enumerable.Range(FIRST, length).Select(index => data.Short(start + index * HALF)).ToArray();
        }

        static int At(IReadOnlyList<int> values, int index) => (uint)index < values.Count ? values[index] : throw new InvalidDataException("Invalid physics remap index.");
    }

    private static int _End(CryPhysicsData data, int start, int count, int stride) =>
        start <= data.Length && count <= (data.Length - start) / stride ? start + count * stride : throw new InvalidDataException("Truncated physics mesh.");
}
