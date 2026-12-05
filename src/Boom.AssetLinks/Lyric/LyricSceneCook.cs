using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Xml.Linq;
using Boom.Remake.Assets.WiiU;

namespace Boom.Remake.Assets.Lyric;

public static class LyricSceneCook
{
    private const string GLOBAL = "/content/Sonic_Crytek/global_textures.wiiu.stream", STREAM = ".wiiu.stream";
    private const string LEVELS = "levels/", SEPARATOR = "/", LEVEL = "%level%/", TERRAIN = "terrain/terrain.dat", INDOOR = "terrain/indoor.dat", MISSION = "mission_mission0.xml";
    private const string RING = "objects/gameplay_assets/ring.cgf";
    private const string VEC2 = "VEC2", VEC3 = "VEC3", SCALAR = "SCALAR", POSITION = "POSITION", NORMAL = "NORMAL", UV = "TEXCOORD_0";
    private const string GLTF = "2.0", DDS_EXTENSION = "MSFT_texture_dds";
    private const int FIRST = 0, EMPTY = 0, LAST = 1, LAYOUT_SCHEMA = 1, VERTEX_BUFFER = 34962, INDEX_BUFFER = 34963, FLOAT = 5126, SHORT = 5123, UINT = 5125;

    public static void Bake(Stream recipe, Func<string, ReadOnlyMemory<byte>> readDiscFile, Stream output, Action<string>? missing = null)
    {
        var link = JsonSerializer.Deserialize<AssetLink>(recipe, AssetLink.JSON);
        link.Validate();
        if (link.Game != Game.Rol || link.Kind != AssetKind.Scene || !link.Source.EndsWith(STREAM, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Expected a Wii U level scene recipe: {link.Id}.");

        var level = Path.GetFileName(link.Source)[..^STREAM.Length];
        var archives = new[] { link.Source, GLOBAL }.Select(path => new Lazy<Dictionary<string, CryArchiveEntry>>(() =>
            CryArchive.DefaultAssets(CryArchive.Read(readDiscFile(path))).ToDictionary(e => e.Name, StringComparer.OrdinalIgnoreCase))).ToArray();
        var prefix = LEVELS + level + SEPARATOR;
        var brushes = CryTerrainBrushes.Read(Required(prefix + TERRAIN), Read(prefix + INDOOR));
        using var source = new MemoryStream(Required(prefix + MISSION).ToArray(), writable: false);
        var mission = CryMissionDocument.Read(source);
        var placed = brushes.Concat(CryMissionGeometry.Read(mission));
        Write(level, CryEnvironmentLight.Read(mission), placed, [RING], Read, Material, Read, output, missing);

        ReadOnlyMemory<byte>? Read(string path)
        {
            var name = path.Replace(LEVEL, prefix, StringComparison.OrdinalIgnoreCase);
            return archives.Select(a => a.Value.TryGetValue(name, out var entry) ? (CryArchiveEntry?)entry : null).FirstOrDefault(e => e != null)?.Decode();
        }

        ReadOnlyMemory<byte> Required(string path) => Read(path) ?? throw new InvalidDataException($"Missing Wii U level asset {path}.");

        XElement? Material(string path)
        {
            if (Read(path) is not {} blob)
                return null;

            using var stream = new MemoryStream(blob.ToArray(), writable: false);
            return CryMissionDocument.Read(stream).Root;
        }
    }

    public static void Write(string level, LyricSceneLight? light, IEnumerable<Brush> brushes, IEnumerable<string> props, Func<string, ReadOnlyMemory<byte>?> readModel, Func<string, XElement?> readMaterial,
        Func<string, ReadOnlyMemory<byte>?> readTexture, Stream output, Action<string>? missing = null)
    {
        var accessors = new List<object>();
        var views = new List<object>();
        using var binary = new MemoryStream();
        var materials = new BindRigMaterials(level, bytes => View(bytes.Span, null), null);
        var meshes = new List<object>();
        var meshIds = new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase);
        var nodes = new List<object> { new() };
        var children = brushes.Select(brush => Mesh(brush.Path) is int mesh ? Node(brush, mesh) : (int?)null).OfType<int>().ToArray();
        Array.ForEach(props.ToArray(), prop => Mesh(prop));
        nodes[FIRST] = new { name = level, children, extras = new { boomBrushLayout = LAYOUT_SCHEMA, boomLighting = light?.ToJson() } };
        var document = new { asset = new { version = GLTF }, scene = FIRST, scenes = new[] { new { name = level, nodes = new[] { FIRST } } },
            nodes, meshes, materials = materials.Materials, accessors, bufferViews = views, buffers = new[] { new { byteLength = binary.Length } },
            images = materials.Images.Count == EMPTY ? null : materials.Images, textures = materials.Textures.Count == EMPTY ? null : materials.Textures,
            extensionsUsed = materials.HasDds ? new[] { DDS_EXTENSION } : null, extensionsRequired = materials.HasDds ? new[] { DDS_EXTENSION } : null };
        using var json = new MemoryStream();
        JsonSerializer.Serialize(json, document, BindRigMaterials.JsonOptions);
        GlbContainer.Write(output, json, binary);

        int Node(Brush brush, int mesh)
        {
            nodes.Add(new { mesh, matrix = _Components(brush.Transform),
                extras = new { boomBrush = new { min = _Components(brush.Minimum), max = _Components(brush.Maximum), layer = brush.Layer } } });
            return nodes.Count - LAST;
        }

        int? Mesh(string path)
        {
            if (meshIds.TryGetValue(path, out var known))
                return known;

            var model = readModel(path);
            if (model == null)
                missing?.Invoke(path);
            var parts = model is {} bytes ? _Parts(path, bytes, readMaterial, readTexture, missing) : [];
            var vectors = new Dictionary<Vector3[], int>();
            var uvs = new Dictionary<Vector2[], int>();
            int? id = parts.Length == EMPTY ? null : meshes.Count;
            if (id != null)
                meshes.Add(new { name = path, primitives = parts.Select(part => Primitive(path, part, vectors, uvs)).ToArray() });
            meshIds.Add(path, id);
            return id;
        }

        object Primitive(string path, CryPart part, Dictionary<Vector3[], int> vectors, Dictionary<Vector2[], int> uvs)
        {
            var material = materials.Add(part, path);
            if (!vectors.TryGetValue(part.Vertices, out var position))
                vectors.Add(part.Vertices, position = Field(part.Vertices, VEC3, FLOAT, VERTEX_BUFFER,
                    _Components(part.Vertices.Aggregate(Vector3.Min)), _Components(part.Vertices.Aggregate(Vector3.Max))));
            if (!uvs.TryGetValue(part.Uv, out var uv))
                uvs.Add(part.Uv, uv = Field(part.Uv, VEC2, FLOAT, VERTEX_BUFFER));
            if (!vectors.TryGetValue(part.Normals, out var normal))
                vectors.Add(part.Normals, normal = Field(part.Normals, VEC3, FLOAT, VERTEX_BUFFER));
            var attributes = new Dictionary<string, int> { [POSITION] = position, [UV] = uv, [NORMAL] = normal };
            var indices = part.Vertices.Length <= ushort.MaxValue
                ? Field(Array.ConvertAll(part.Indices, i => checked((ushort)i)), SCALAR, SHORT, INDEX_BUFFER)
                : Field(part.Indices, SCALAR, UINT, INDEX_BUFFER);
            return new { attributes, indices, material };
        }

        int Field<T>(T[] data, string type, int componentType, int target, float[]? min = null, float[]? max = null) where T : unmanaged
        {
            var bufferView = View(MemoryMarshal.AsBytes(data.AsSpan()), target);
            accessors.Add(new { bufferView, componentType, count = data.Length, type, min, max });
            return accessors.Count - LAST;
        }

        int View(ReadOnlySpan<byte> bytes, int? target)
        {
            GlbContainer.Align(binary);
            views.Add(new { buffer = FIRST, byteOffset = binary.Length, byteLength = bytes.Length, target });
            binary.Write(bytes);
            return views.Count - LAST;
        }
    }

    private static CryPart[] _Parts(string path, ReadOnlyMemory<byte> model, Func<string, XElement?> readMaterial,
        Func<string, ReadOnlyMemory<byte>?> readTexture, Action<string>? missing)
    {
        var slots = new CryMaterialSlots(path, readMaterial, readTexture, missing);
        return CryVisibleMesh.Read(model).Where(part => part.Indices.Length > EMPTY).Select(slots.Resolve).OfType<CryPart>().ToArray();
    }

    private static float[] _Components(Vector3 v) => [v.X, v.Y, v.Z];
    private static float[] _Components(Matrix4x4 v) => [v.M11, v.M12, v.M13, v.M14, v.M21, v.M22, v.M23, v.M24,
        v.M31, v.M32, v.M33, v.M34, v.M41, v.M42, v.M43, v.M44];
}
