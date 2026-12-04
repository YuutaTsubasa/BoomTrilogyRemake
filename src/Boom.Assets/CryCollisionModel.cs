using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Assets;

public readonly record struct CryCollisionShape(ImmutableArray<Vector3> Vertices, ImmutableArray<int> Indices)
{
    public string Material { get; init; } = string.Empty;
    public int DefaultSlot { get; init; }
    public ImmutableArray<int>? FaceSlots { get; init; }
}

public static class CryCollisionModel
{
    private const uint NODE = 0xcccc000b, MESH = 0xcccc0000, PHYSICS = 0xcccc0018;
    private const int NODE_MESH = 64, NODE_MATERIAL = 76, PHYSICS_LINK = 92, MATERIAL_NAME = 8, NAME_BYTES = 128;
    private const int COMPONENT = sizeof(float);

    public static ImmutableArray<CryCollisionShape> Read(ReadOnlyMemory<byte> model)
    {
        var chunks = CryModelChunks.Read(model);
        return chunks.Values.Where(chunk => chunk.Type == NODE).Select<CryModelChunk, CryCollisionShape?>(node =>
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
            if (decoded is not {} shape)
                return null;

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
                DefaultSlot = data.DefaultSlot,
                Material = hasMaterial ? material.Text(MATERIAL_NAME, NAME_BYTES) : string.Empty
            };
        }).OfType<CryCollisionShape>().ToImmutableArray();
    }
}
