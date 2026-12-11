using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Assets;

public readonly record struct StaticGlbPlacement(int Mesh, Matrix4x4 Transform, uint LightMask = StaticSceneLight.NO_MASK, string? Name = null);
public readonly record struct StaticGlbPrimitive(HandheldVertex[] Vertices, int[] Indices, uint? SourceMaterialId, int? Material = null);

public readonly record struct StaticGlbScene(StaticGlbPrimitive[][] Meshes, StaticGlbPlacement[] Placements, StaticGlbMaterial[] Materials,
    StaticSceneLight[] Lights)
{
    public StaticGlbScene(StaticGlbPrimitive[][] meshes, StaticGlbPlacement[] placements) : this(meshes, placements, [], []) { }
    public StaticGlbScene(StaticGlbPrimitive[][] meshes, StaticGlbPlacement[] placements, StaticGlbMaterial[] materials)
        : this(meshes, placements, materials, []) { }

    private const string SCENES = "scenes", ACTIVE = "scene", NODES = "nodes", MESHES = "meshes", MESH = "mesh", MATRIX = "matrix";
    private const string CHILDREN = "children", SKIN = "skin", TRANSLATION = "translation", ROTATION = "rotation", SCALE = "scale";
    private const string PRIMITIVES = "primitives", MODE = "mode", ATTRIBUTES = "attributes", POSITION = "POSITION", NORMAL = "NORMAL";
    private const string UV = "TEXCOORD_0", COLOR = "COLOR_0", INDICES = "indices", EXTRAS = "extras", SOURCE_MATERIAL = "sourceMaterialId";
    private const string MATERIAL = "material", NAME = "name";
    private const string LIGHTS = "handheldLights", LIGHT_MASK = "lightMask", MASK = "mask", LIGHT_COLOR = "color", DIRECTION = "direction";
    private const string VEC2 = "VEC2", VEC3 = "VEC3", VEC4 = "VEC4";
    private const int FIRST = 0, TRIANGLE = 3, TRIANGLES = 4;
    private const float AFFINE_W = 1f;
    private const double ORTHOGONAL_TOLERANCE = 1e-5;

    public static StaticGlbScene Read(string name, ReadOnlyMemory<byte> bytes) => GlbData.Open(name, bytes, _Read);

    private static StaticGlbScene _Read(GlbData data)
    {
        var root = data.Root;
        var materials = StaticGlbMaterial.Read(data);
        var meshes = root.GetProperty(MESHES).Items()
            .Select(mesh => mesh.GetProperty(PRIMITIVES).Items().Select(part => _Primitive(data, part, materials.Length)).ToArray()).ToArray();
        var nodes = root.GetProperty(NODES).Items();
        var scene = root.GetProperty(SCENES)[root.GetProperty(ACTIVE).GetInt32()];
        var roots = scene.GetProperty(NODES).Items().Select(node => node.GetInt32()).ToArray();
        if (roots.Distinct().Count() != roots.Length)
            throw new InvalidDataException("Duplicate static GLB scene node.");

        var placements = roots.Select(index => _Placement(nodes[index], meshes.Length)).ToArray();
        return new(meshes, placements, materials, _Lights(scene));
    }

    private static StaticGlbPlacement _Placement(JsonElement node, int meshCount)
    {
        if (node.TryGetProperty(CHILDREN, out _) || node.TryGetProperty(SKIN, out _))
            throw new InvalidDataException("Expected a flat static GLB node.");

        if (node.TryGetProperty(TRANSLATION, out _) || node.TryGetProperty(ROTATION, out _) || node.TryGetProperty(SCALE, out _))
            throw new InvalidDataException("Static GLB nodes require a matrix or the default transform.");

        var mesh = node.GetProperty(MESH).GetInt32();
        if (mesh < FIRST || mesh >= meshCount)
            throw new InvalidDataException("Static GLB node refers to a nonexistent mesh.");

        var transform = node.TryGetProperty(MATRIX, out var value) ? GlbData.Packed<Matrix4x4>(value) : Matrix4x4.Identity;
        if (transform.M14 != FIRST || transform.M24 != FIRST || transform.M34 != FIRST || transform.M44 != AFFINE_W)
            throw new InvalidDataException("Static GLB node transform must be affine.");

        var x = new Vector3(transform.M11, transform.M12, transform.M13);
        var y = new Vector3(transform.M21, transform.M22, transform.M23);
        var z = new Vector3(transform.M31, transform.M32, transform.M33);
        if (!_Orthogonal(x, y) || !_Orthogonal(y, z) || !_Orthogonal(z, x))
            throw new InvalidDataException("Static GLB node transform cannot be decomposed into TRS.");

        var mask = _ObjectExtras(node) is { } extras && extras.TryGetProperty(LIGHT_MASK, out var valueMask)
            ? valueMask.GetUInt32() : FIRST;
        var name = node.TryGetProperty(NAME, out var label) && label.ValueKind == JsonValueKind.String ? label.GetString() : null;
        return new(mesh, transform, mask, name);
    }

    private static StaticSceneLight[] _Lights(JsonElement scene) =>
        _ObjectExtras(scene) is { } extras && extras.TryGetProperty(LIGHTS, out var lights)
            ? lights.Items().Select(_Light).ToArray() : [];

    private static JsonElement? _ObjectExtras(JsonElement owner) =>
        owner.TryGetProperty(EXTRAS, out var extras) && extras.ValueKind == JsonValueKind.Object ? extras : null;

    private static StaticSceneLight _Light(JsonElement light)
    {
        var mask = light.GetProperty(MASK).GetUInt32();
        var color = GlbData.Packed<Vector3>(light.GetProperty(LIGHT_COLOR));
        var direction = GlbData.Packed<Vector3>(light.GetProperty(DIRECTION));
        if (mask == FIRST || !float.IsFinite(color.LengthSquared()) || !float.IsFinite(direction.LengthSquared()))
            throw new InvalidDataException("Invalid static GLB light.");

        return new(mask, color, direction);
    }

    private static bool _Orthogonal(Vector3 a, Vector3 b)
    {
        var dot = _Dot(a, b);
        return dot * dot <= ORTHOGONAL_TOLERANCE * ORTHOGONAL_TOLERANCE * _Dot(a, a) * _Dot(b, b);
    }

    private static double _Dot(Vector3 a, Vector3 b) => (double)a.X * b.X + (double)a.Y * b.Y + (double)a.Z * b.Z;

    private static StaticGlbPrimitive _Primitive(GlbData data, JsonElement part, int materialCount)
    {
        var indices = part.GetProperty(INDICES);
        var indexCount = data.Count(indices);
        if (part.TryGetProperty(MODE, out var mode) && mode.GetInt32() != TRIANGLES || indexCount < TRIANGLE || indexCount % TRIANGLE != FIRST)
            throw new InvalidDataException("Expected indexed static triangles.");

        var attributes = part.GetProperty(ATTRIBUTES);
        var position = attributes.GetProperty(POSITION);
        var count = data.Count(position);
        var positions = data.Read<Vector3>(position, VEC3, GlbData.FLOAT, count);
        var normals = data.Read<Vector3>(attributes.GetProperty(NORMAL), VEC3, GlbData.FLOAT, count);
        var uv = data.Read<Vector2>(attributes.GetProperty(UV), VEC2, GlbData.FLOAT, count);
        var colors = attributes.TryGetProperty(COLOR, out var color) ? data.Read<Vector4>(color, VEC4, GlbData.FLOAT, count) : null;
        var vertices = positions.Select((point, i) => new HandheldVertex(point, normals[i], uv[i], colors?[i] ?? Vector4.One)).ToArray();
        if (vertices.Any(vertex => !_Finite(vertex)))
            throw new InvalidDataException("Nonfinite static GLB vertex.");

        return new(vertices, data.Indices(indices, indexCount, count), _SourceMaterial(part), _MaterialIndex(part, materialCount));
    }

    private static int? _MaterialIndex(JsonElement part, int materialCount)
    {
        if (!part.TryGetProperty(MATERIAL, out var material))
            return null;

        var index = material.GetInt32();
        if (index < FIRST || index >= materialCount)
            throw new InvalidDataException("Static GLB primitive refers to a nonexistent material.");

        return index;
    }

    private static uint? _SourceMaterial(JsonElement part) =>
        part.TryGetProperty(EXTRAS, out var extras) && extras.TryGetProperty(SOURCE_MATERIAL, out var material) ? material.GetUInt32() : null;

    private static bool _Finite(HandheldVertex vertex) =>
        float.IsFinite(vertex.Position.LengthSquared()) && float.IsFinite(vertex.Normal.LengthSquared())
        && _FiniteUv(vertex.TexCoord) && float.IsFinite(vertex.Color.LengthSquared());

    private static bool _FiniteUv(Vector2 uv) => float.IsFinite(uv.X) && float.IsFinite(uv.Y);
}
