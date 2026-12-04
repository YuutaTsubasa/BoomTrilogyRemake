using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Assets;

public sealed record CryCollisionShape(ImmutableArray<Vector3> Vertices, ImmutableArray<int> Indices)
{
    public string Material { get; init; } = string.Empty;
    public int DefaultSlot { get; init; }
    public ImmutableArray<int>? FaceSlots { get; init; }
}

public static class CryCollisionModel
{
    private const uint NODE = 0xcccc000b, MESH = 0xcccc0000, PHYSICS = 0xcccc0018;
    private const int NODE_MESH = 64, NODE_MATERIAL = 76, NODE_MATRIX = 84, PHYSICS_LINK = 92, MATERIAL_NAME = 8, NAME_BYTES = 128;
    private const int X = 0, Y = 1, Z = 2, ROW = 4, THIRD_ROW = 8, TRANSLATION = 12, USED_COMPONENTS = 15, COMPONENT = sizeof(float);
    private const float CM_TO_METRES = .01f, AFFINE_W = 1f, BASIS_W = 0f;

    public static ImmutableArray<CryCollisionShape> Read(ReadOnlyMemory<byte> model)
    {
        var chunks = CryModelChunks.Read(model);
        return chunks.Values.Where(chunk => chunk.Type == NODE).Select(node =>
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
            var shape = data.Kind == CryPhysicsData.MESH
                ? CryCollisionTriangles.Read(data, () => CryCollisionStreams.Read(chunks, mesh)) : CryCollisionPrimitives.Read(data);
            if (shape == null)
                return null;

            if (node.Data.Length < NODE_MATRIX + USED_COMPONENTS * COMPONENT)
                throw new InvalidDataException("Truncated node transform.");

            var transform = _Transform(node);
            var vertices = shape.Vertices.Select(vertex => Vector3.Transform(vertex, transform)).ToImmutableArray();
            if (vertices.Any(vertex => !float.IsFinite(vertex.X) || !float.IsFinite(vertex.Y) || !float.IsFinite(vertex.Z)))
                throw new InvalidDataException("Non-finite physics vertices or node transform.");

            var material = chunks.GetValueOrDefault(node.Int(NODE_MATERIAL));
            if (material != null && material.Data.Length < MATERIAL_NAME + NAME_BYTES)
                throw new InvalidDataException("Truncated physics material.");

            return shape with
            {
                Vertices = vertices,
                DefaultSlot = data.DefaultSlot,
                Material = material?.Text(MATERIAL_NAME, NAME_BYTES) ?? string.Empty
            };
        }).OfType<CryCollisionShape>().ToImmutableArray();
    }

    private static Matrix4x4 _Transform(CryModelChunk node)
    {
        float At(int component) => node.Float(NODE_MATRIX + component * COMPONENT);
        return new(At(X), At(Y), At(Z), BASIS_W, At(ROW), At(ROW + Y), At(ROW + Z), BASIS_W, At(THIRD_ROW), At(THIRD_ROW + Y), At(THIRD_ROW + Z), BASIS_W,
            At(TRANSLATION) * CM_TO_METRES, At(TRANSLATION + Y) * CM_TO_METRES, At(TRANSLATION + Z) * CM_TO_METRES, AFFINE_W);
    }
}
