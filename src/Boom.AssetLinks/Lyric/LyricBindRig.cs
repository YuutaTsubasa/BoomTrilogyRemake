using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Boom.Remake.Assets.Lyric;

public static class LyricBindRig
{
    private const int FIRST = 0, EMPTY = 0, SINGLE_RIG = 0, RIG_SCHEMA = 1, AFFINE_W = 1;
    private const string VEC2 = "VEC2", VEC3 = "VEC3", VEC4 = "VEC4", SCALAR = "SCALAR", MAT4 = "MAT4";
    private const string POSITION = "POSITION", NORMAL = "NORMAL", UV = "TEXCOORD_0", JOINTS = "JOINTS_0", WEIGHTS = "WEIGHTS_0";
    private const string NAME = "name", CHILDREN = "children", EXTRAS = "extras", TRANSLATION = "translation", ROTATION = "rotation", SCALE = "scale";
    private const string RIG_SUFFIX = " skeleton", GLTF = "2.0", DDS_EXTENSION = "MSFT_texture_dds";
    private const int VERTEX_BUFFER = 34962, INDEX_BUFFER = 34963, FLOAT = 5126, SHORT = 5123, UINT = 5125;
    private const float Y_UP = -MathF.PI / 2f;

    public static void Write(string name, ReadOnlyMemory<byte> character, Func<CryPart, CryPart?> resolveMaterial,
        Func<LyricDiffuseImage, ReadOnlyMemory<byte>> png, Stream output)
    {
        var chunks = CryModelChunks.Read(character);
        var skin = CryCharacterSkin.Read(Chunk(CryCharacterSkin.BONE_DESCRIPTORS), Chunk(CryCharacterSkin.INTERNAL_VERTICES), Chunk(CryCharacterSkin.EXTERNAL_VERTEX_MAP));
        var parts = CryVisibleMesh.Read(chunks).Where(p => p.Indices.Length > EMPTY).Select(resolveMaterial).OfType<CryPart>().ToArray();
        Write(name, skin, parts, png, output);

        ReadOnlyMemory<byte> Chunk(uint kind) => chunks.Values.Where(c => c.Type == kind).Select(c => (ReadOnlyMemory<byte>?)c.Data).SingleOrDefault()
            ?? throw new InvalidDataException($"Missing Wii U character skin chunk {kind:X8}.");
    }

    public static void Write(string name, CryCharacterSkin skin, CryPart[] parts, Func<LyricDiffuseImage, ReadOnlyMemory<byte>> png, Stream output)
    {
        if (parts.Length == EMPTY || parts.Any(p => p.Vertices.Length != skin.Vertices.Length || p.Indices.Length == EMPTY))
            throw new InvalidDataException($"Missing Wii U skinned vertices for {name}.");

        var accessors = new List<object>();
        var views = new List<object>();
        using var binary = new MemoryStream();
        var materials = new BindRigMaterials(name, ViewImage, png);
        var vectors = new Dictionary<Vector3[], int>();
        var uvs = new Dictionary<Vector2[], int>();
        var primitives = parts.Select(Primitive).ToArray();
        var bones = skin.Bones;
        var joints = Enumerable.Range(FIRST, bones.Length).ToArray();
        var nodes = joints.Select(i => (object)_Bone(bones, joints, i)).ToList();
        var skeleton = nodes.Count;
        nodes.Add(new { name = name + RIG_SUFFIX, matrix = _Components(Matrix4x4.CreateRotationX(Y_UP)), children = joints.Where(i => bones[i].Parent < FIRST) });
        var inverseBindMatrices = Field(Array.ConvertAll(bones, b => b.InverseBind with { M44 = AFFINE_W }), MAT4, FLOAT);
        var body = nodes.Count;
        nodes.Add(new { name, mesh = SINGLE_RIG, skin = SINGLE_RIG, extras = new { boomHeroRig = RIG_SCHEMA } });
        var document = new { asset = new { version = GLTF }, scene = FIRST, scenes = new[] { new { name, nodes = new[] { skeleton, body } } },
            nodes, meshes = new[] { new { name, primitives } }, materials = materials.Materials, accessors, bufferViews = views,
            buffers = new[] { new { byteLength = binary.Length } }, images = materials.Images.Count == EMPTY ? null : materials.Images, textures = materials.Textures.Count == EMPTY ? null : materials.Textures,
            extensionsUsed = materials.HasDds ? new[] { DDS_EXTENSION } : null, skins = new[] { new { name, skeleton, joints, inverseBindMatrices } } };
        using var json = new MemoryStream();
        JsonSerializer.Serialize(json, document, BindRigMaterials.JsonOptions);
        GlbContainer.Write(output, json, binary);

        object Primitive(CryPart part)
        {
            var material = materials.Add(part);
            if (!vectors.TryGetValue(part.Vertices, out var position))
                vectors.Add(part.Vertices, position = Field(part.Vertices, VEC3, FLOAT, VERTEX_BUFFER, min: _Components(part.Vertices.Aggregate(Vector3.Min)), max: _Components(part.Vertices.Aggregate(Vector3.Max))));
            if (!uvs.TryGetValue(part.Uv, out var uv))
                uvs.Add(part.Uv, uv = Field(part.Uv, VEC2, FLOAT, VERTEX_BUFFER));
            if (!vectors.TryGetValue(part.Normals, out var normal))
                vectors.Add(part.Normals, normal = Field(part.Normals, VEC3, FLOAT, VERTEX_BUFFER));
            var jointValues = skin.Vertices.SelectMany(v => new[] { checked((ushort)v.A), checked((ushort)v.B), checked((ushort)v.C), checked((ushort)v.D) }).ToArray();
            var attributes = new Dictionary<string, int> { [POSITION] = position, [UV] = uv, [NORMAL] = normal,
                [JOINTS] = Field(jointValues, VEC4, SHORT, VERTEX_BUFFER, skin.Vertices.Length),
                [WEIGHTS] = Field(Array.ConvertAll(skin.Vertices, v => v.Weights), VEC4, FLOAT, VERTEX_BUFFER) };
            var indices = part.Vertices.Length <= ushort.MaxValue
                ? Field(Array.ConvertAll(part.Indices, i => checked((ushort)i)), SCALAR, SHORT, INDEX_BUFFER)
                : Field(part.Indices, SCALAR, UINT, INDEX_BUFFER);
            return new { attributes, indices, material };
        }

        int Field<T>(T[] data, string type, int componentType, int? target = null, int? items = null, float[]? min = null, float[]? max = null) where T : unmanaged
        {
            var bufferView = View(MemoryMarshal.AsBytes(data.AsSpan()), target);
            var index = accessors.Count;
            accessors.Add(new { bufferView, componentType, count = items ?? data.Length, type, min, max });
            return index;
        }

        int ViewImage(ReadOnlyMemory<byte> bytes) => View(bytes.Span, null);

        int View(ReadOnlySpan<byte> bytes, int? target)
        {
            GlbContainer.Align(binary);
            var index = views.Count;
            views.Add(new { buffer = FIRST, byteOffset = binary.Length, byteLength = bytes.Length, target });
            binary.Write(bytes);
            return index;
        }
    }

    private static Dictionary<string, object> _Bone(Bone[] bones, int[] joints, int index)
    {
        var bone = bones[index];
        if (!Matrix4x4.Decompose(bone.LocalBind, out var scale, out var rotation, out var translation))
            throw new InvalidDataException($"Invalid bind transform for {bone.Name}.");

        var q = Quaternion.Normalize(rotation);
        var node = new Dictionary<string, object> { [NAME] = bone.Name, [TRANSLATION] = _Components(translation), [SCALE] = _Components(scale),
            [ROTATION] = new[] { q.X, q.Y, q.Z, q.W }, [EXTRAS] = new { jointId = bone.Id, localBind = _Components(bone.LocalBind), inverseBindW = bone.InverseBind.M44 } };
        var children = joints.Where(i => bones[i].Parent == index).ToArray();
        if (children.Length > EMPTY)
            node.Add(CHILDREN, children);
        return node;
    }

    private static float[] _Components(Vector3 v) => [v.X, v.Y, v.Z];
    private static float[] _Components(Matrix4x4 v) => [v.M11, v.M12, v.M13, v.M14, v.M21, v.M22, v.M23, v.M24,
        v.M31, v.M32, v.M33, v.M34, v.M41, v.M42, v.M43, v.M44];
}
