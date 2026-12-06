using System.Numerics;

namespace Boom.Remake.Assets;

public static class CryVisibleMesh
{
    private const uint NODE = 0xcccc000b, MESH = 0xcccc0000;
    private const int FIRST = 0, NEXT = 1, THIRD = 2, TRIANGLE = 3, WORD = sizeof(int);
    private const int NODE_NAME = 64, NODE_MATERIAL = 76, MAT_NAME = 8, MAT_LENGTH = 128;
    private const char HELPER = '$';

    public static CryPart[] Read(ReadOnlyMemory<byte> model) => Read(CryModelChunks.Read(model));

    public static CryPart[] Read(IReadOnlyDictionary<int, CryModelChunk> chunks)
    {
        return chunks.Values.Where(node => node.Type == NODE).SelectMany(node => _Parts(chunks, node)).ToArray();
    }

    private static CryPart[] _Parts(IReadOnlyDictionary<int, CryModelChunk> chunks, CryModelChunk node)
    {
        if (node.Data.Length < NODE_NAME + WORD)
            throw new InvalidDataException("Truncated visible CryEngine node.");

        if (node.Text(FIRST, NODE_NAME).StartsWith(HELPER) || !chunks.TryGetValue(node.Int(NODE_NAME), out var mesh) || mesh.Type != MESH)
            return [];

        if (mesh.Data.Length < CryMeshStreams.INDICES + WORD)
            throw new InvalidDataException("Truncated visible CryEngine mesh.");

        if (!chunks.TryGetValue(mesh.Int(CryMeshStreams.POSITIONS), out var positions) || !chunks.TryGetValue(mesh.Int(CryMeshStreams.INDICES), out var elements))
            return [];

        var transform = CryMeshStreams.NodeTransform(node);
        var vertices = Array.ConvertAll(CryMeshStreams.Vectors(positions), v => Vector3.Transform(v, transform));
        var indices = CryMeshStreams.Elements(elements);
        if (indices.Length % TRIANGLE != FIRST || indices.Any(i => (uint)i >= vertices.Length))
            throw new InvalidDataException("Invalid visible CryEngine triangle indices.");

        return _Split(chunks, node, mesh, transform, vertices, indices);
    }

    private static CryPart[] _Split(IReadOnlyDictionary<int, CryModelChunk> chunks, CryModelChunk node, CryModelChunk mesh, Matrix4x4 transform,
        Vector3[] vertices, int[] indices)
    {
        var normals = _Normals(chunks.TryGetValue(mesh.Int(CryMeshStreams.NORMALS), out var normalStream) ? normalStream : null, transform, vertices, indices);
        var uv = chunks.TryGetValue(mesh.Int(CryMeshStreams.UV), out var uvStream) && uvStream.Data.Length >= CryMeshStreams.HEADER && uvStream.Int(CryMeshStreams.COUNT) == vertices.Length
            ? CryMeshStreams.Coordinates(uvStream) : new Vector2[vertices.Length];
        var hasMaterial = chunks.TryGetValue(node.Int(NODE_MATERIAL), out var material);
        if (hasMaterial && material.Data.Length < MAT_NAME + MAT_LENGTH)
            throw new InvalidDataException("Truncated visible mesh material.");

        var name = hasMaterial ? material.Text(MAT_NAME, MAT_LENGTH) : string.Empty;
        if (!chunks.TryGetValue(mesh.Int(CryMeshStreams.SUBSETS), out var subsets))
            throw new InvalidDataException("Missing visible mesh subsets.");

        return CryMeshStreams.Ranges(subsets, indices.Length).Select(range => new CryPart(name, range.Material, vertices, normals, uv,
            indices.AsSpan(range.Start, range.Count).ToArray(), Surface: null, DiffuseImage: null)).ToArray();
    }

    private static Vector3[] _Normals(CryModelChunk? normals, Matrix4x4 transform, Vector3[] vertices, int[] indices)
    {
        if (normals is {} stream && stream.Data.Length >= CryMeshStreams.HEADER && stream.Int(CryMeshStreams.COUNT) == vertices.Length &&
            stream.Int(CryMeshStreams.STRIDE) == CryMeshStreams.VECTOR && Matrix4x4.Invert(transform, out var inverse))
        {
            var normalMatrix = Matrix4x4.Transpose(inverse);
            return Array.ConvertAll(CryMeshStreams.Vectors(stream), v => Unit(Vector3.TransformNormal(v, normalMatrix)));
        }

        var result = new Vector3[vertices.Length];
        Array.ForEach(Enumerable.Range(FIRST, indices.Length / TRIANGLE).ToArray(), face =>
        {
            var offset = face * TRIANGLE;
            var a = indices[offset];
            var b = indices[offset + NEXT];
            var c = indices[offset + THIRD];
            var normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            result[a] += normal;
            result[b] += normal;
            result[c] += normal;
        });
        return Array.ConvertAll(result, Unit);

        static Vector3 Unit(Vector3 v) => v.LengthSquared() > FIRST ? Vector3.Normalize(v) : Vector3.UnitZ;
    }
}
