using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Assets;

public readonly record struct CryCollisionShape(ImmutableArray<Vector3> Vertices, ImmutableArray<int> Indices, string Material, int DefaultSlot,
    ImmutableArray<int>? FaceSlots)
{
    private const int NO_SLOT = 0;

    public static CryCollisionShape Unplaced(ImmutableArray<Vector3> vertices, ImmutableArray<int> indices) =>
        new(vertices, indices, string.Empty, NO_SLOT, null);
}

public static class CryCollisionModel
{
    private const uint NODE = 0xcccc000b, MESH = 0xcccc0000, PHYSICS = 0xcccc0018;
    private const int NODE_MESH = 64, NODE_MATERIAL = 76, PHYSICS_LINK = 92, MATERIAL_NAME = 8, NAME_BYTES = 128;
    private const int COMPONENT = sizeof(float);

    public static ImmutableArray<CryCollisionShape> Read(ReadOnlyMemory<byte> model)
    {
        var chunks = CryModelChunks.Read(model);
        return chunks.Values.Where(chunk => chunk.Type == NODE).Select(node => _Shape(chunks, node))
            .OfType<CryCollisionShape>().ToImmutableArray();
    }

    private static CryCollisionShape? _Shape(IReadOnlyDictionary<int, CryModelChunk> chunks, CryModelChunk node)
    {
        if (node.Data.Length < NODE_MESH + COMPONENT)
            throw new InvalidDataException("Truncated model node.");

        if (!chunks.TryGetValue(node.Int(NODE_MESH), out var mesh) || mesh.Type != MESH)
            return null;

        if (mesh.Data.Length < PHYSICS_LINK + COMPONENT)
            throw new InvalidDataException("Truncated model mesh.");

        if (!chunks.TryGetValue(mesh.Int(PHYSICS_LINK), out var physics) || physics.Type != PHYSICS)
            return null;

        var data = new CryPhysicsData(physics.Data);
        var decoded = data.Kind == CryPhysicsData.MESH
            ? CryCollisionTriangles.Read(data, () => CryCollisionStreams.Read(chunks, mesh)) : CryCollisionPrimitives.Read(data);
        return decoded is {} shape ? _Place(chunks, node, data.DefaultSlot, shape) : null;
    }

    private static CryCollisionShape _Place(IReadOnlyDictionary<int, CryModelChunk> chunks, CryModelChunk node, int defaultSlot,
        CryCollisionShape shape)
    {
        var transform = CryMeshStreams.NodeTransform(node);
        var vertices = shape.Vertices.Select(vertex => Vector3.Transform(vertex, transform)).ToImmutableArray();
        if (vertices.Any(vertex => !float.IsFinite(vertex.X) || !float.IsFinite(vertex.Y) || !float.IsFinite(vertex.Z)))
            throw new InvalidDataException("Non-finite physics vertices or node transform.");

        var hasMaterial = chunks.TryGetValue(node.Int(NODE_MATERIAL), out var material);
        if (hasMaterial && material.Data.Length < MATERIAL_NAME + NAME_BYTES)
            throw new InvalidDataException("Truncated physics material.");

        return shape with
        {
            Vertices = vertices,
            DefaultSlot = defaultSlot,
            Material = hasMaterial ? material.Text(MATERIAL_NAME, NAME_BYTES) : string.Empty
        };
    }
}
