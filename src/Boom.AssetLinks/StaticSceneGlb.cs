using System.Numerics;
using System.Text.Json;
using Boom.Remake.Assets.Lyric;

namespace Boom.Remake.Assets;

public readonly record struct StaticSceneNode(string Name, uint MeshId, Matrix4x4 Transform);

public static class StaticSceneGlb
{
    private readonly record struct Mesh(Primitive[] Primitives, MeshExtras Extras);
    private readonly record struct MeshExtras(uint SourceMeshId);
    private readonly record struct Primitive(Dictionary<string, int> Attributes, int Indices, PrimitiveExtras Extras);
    private readonly record struct PrimitiveExtras(uint SourceMaterialId);

    private const int FIRST = 0, TRIANGLE = 3, FLOAT = 5126, SHORT = 5123, VERTEX = 34962, INDEX = 34963;
    private const float AFFINE_W = 1f;
    private const double ORTHOGONAL_TOLERANCE = 1e-5;
    private const string VERSION = "2.0", VEC2 = "VEC2", VEC3 = "VEC3", VEC4 = "VEC4", SCALAR = "SCALAR";
    private const string POSITION = "POSITION", NORMAL = "NORMAL", UV = "TEXCOORD_0", COLOR = "COLOR_0";

    public static void Write(Stream output, string name, IReadOnlyDictionary<uint, HandheldMesh> meshes, IReadOnlyList<StaticSceneNode> placements)
    {
        if (placements.Count == FIRST)
            throw new InvalidDataException("A static scene needs at least one placement.");

        using var binary = new MemoryStream();
        using var json = new MemoryStream();
        var buffers = new GlbBuffers(binary);
        var ids = placements.Select(node => node.MeshId).Distinct().ToArray();
        var slots = ids.Select((id, index) => (id, index)).ToDictionary(pair => pair.id, pair => pair.index);
        var geometry = ids.Select(id => _Mesh(meshes, id, buffers)).ToArray();
        var nodes = placements.Select(node => new { name = node.Name, mesh = slots[node.MeshId], matrix = _Matrix(node.Transform) }).ToArray();
        var roots = Enumerable.Range(FIRST, nodes.Length).ToArray();
        var document = new
        {
            asset = new { version = VERSION },
            scene = FIRST,
            scenes = new[] { new { name, nodes = roots } },
            nodes,
            meshes = geometry,
            buffers = new[] { new { byteLength = binary.Length } },
            bufferViews = buffers.Views,
            accessors = buffers.Accessors
        };
        JsonSerializer.Serialize(json, document, AssetLink.JSON);
        GlbContainer.Write(output, json, binary);
    }

    private static Mesh _Mesh(IReadOnlyDictionary<uint, HandheldMesh> meshes, uint id, GlbBuffers buffers)
    {
        if (!meshes.TryGetValue(id, out var mesh) || mesh.Id != id)
            throw new InvalidDataException($"Missing scene mesh {id}.");

        var primitives = mesh.Parts.Where(part => part.Indices.Length > FIRST).Select(part => _Primitive(buffers, part)).ToArray();
        if (primitives.Length == FIRST)
            throw new InvalidDataException($"Scene mesh {id} has no triangles.");

        return new(primitives, new(id));
    }

    private static Primitive _Primitive(GlbBuffers buffers, HandheldMeshPart part)
    {
        if (part.Indices.Length % TRIANGLE != FIRST || part.Indices.Any(index => index >= part.Vertices.Length || index == ushort.MaxValue))
            throw new InvalidDataException("Invalid scene triangle indices.");

        if (part.Vertices.Any(vertex => !_Finite(vertex)))
            throw new InvalidDataException("Nonfinite scene vertex.");

        var positions = Array.ConvertAll(part.Vertices, vertex => vertex.Position);
        var attributes = new Dictionary<string, int>
        {
            [POSITION] = buffers.Field(positions, VEC3, FLOAT, VERTEX, min: _Components(positions.Aggregate(Vector3.Min)),
                max: _Components(positions.Aggregate(Vector3.Max))),
            [NORMAL] = buffers.Field(Array.ConvertAll(part.Vertices, vertex => vertex.Normal), VEC3, FLOAT, VERTEX),
            [UV] = buffers.Field(Array.ConvertAll(part.Vertices, vertex => vertex.TexCoord), VEC2, FLOAT, VERTEX),
            [COLOR] = buffers.Field(Array.ConvertAll(part.Vertices, vertex => vertex.Color), VEC4, FLOAT, VERTEX)
        };
        var indices = buffers.Field(part.Indices, SCALAR, SHORT, INDEX);
        return new(attributes, indices, new(part.Material));
    }

    private static float[] _Components(Vector3 value) => [value.X, value.Y, value.Z];

    private static float[] _Matrix(Matrix4x4 value)
    {
        var matrix = _Components(value);
        if (!matrix.All(float.IsFinite))
            throw new InvalidDataException("Nonfinite scene transform.");

        if (value.M14 != FIRST || value.M24 != FIRST || value.M34 != FIRST || value.M44 != AFFINE_W)
            throw new InvalidDataException("Scene transform must be affine.");

        var x = new Vector3(value.M11, value.M12, value.M13);
        var y = new Vector3(value.M21, value.M22, value.M23);
        var z = new Vector3(value.M31, value.M32, value.M33);
        if (!_Orthogonal(x, y) || !_Orthogonal(y, z) || !_Orthogonal(z, x))
            throw new InvalidDataException("Scene transform cannot be decomposed into TRS.");

        return matrix;
    }

    private static float[] _Components(Matrix4x4 value) => [value.M11, value.M12, value.M13, value.M14, value.M21, value.M22, value.M23, value.M24,
        value.M31, value.M32, value.M33, value.M34, value.M41, value.M42, value.M43, value.M44];

    private static bool _Orthogonal(Vector3 a, Vector3 b)
    {
        var dot = _Dot(a, b);
        return dot * dot <= ORTHOGONAL_TOLERANCE * ORTHOGONAL_TOLERANCE * _Dot(a, a) * _Dot(b, b);
    }

    private static double _Dot(Vector3 a, Vector3 b) => (double)a.X * b.X + (double)a.Y * b.Y + (double)a.Z * b.Z;

    private static bool _Finite(HandheldVertex vertex) =>
        float.IsFinite(vertex.Position.LengthSquared()) && float.IsFinite(vertex.Normal.LengthSquared())
        && _FiniteUv(vertex.TexCoord) && float.IsFinite(vertex.Color.LengthSquared());

    private static bool _FiniteUv(Vector2 uv) => float.IsFinite(uv.X) && float.IsFinite(uv.Y);
}
