using System.Text.Json;
using System.Xml.Linq;
using Boom.Remake.Assets.WiiU;

namespace Boom.Remake.Assets.Lyric;

public static class LyricSceneCook
{
    private const string GLOBAL = "/content/Sonic_Crytek/global_textures.wiiu.stream", STREAM = ".wiiu.stream";
    private const string LEVELS = "levels/", SEPARATOR = "/", LEVEL = "%level%/", TERRAIN = "terrain/terrain.dat", INDOOR = "terrain/indoor.dat", MISSION = "mission_mission0.xml";
    private const string RING = "objects/gameplay_assets/ring.cgf";
    private const string GLTF = "2.0", DDS_EXTENSION = "MSFT_texture_dds";
    private const int FIRST = 0, EMPTY = 0, LAST = 1, LAYOUT_SCHEMA = 1;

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
        using var binary = new MemoryStream();
        var glb = new LyricSceneGlb(level, binary, readModel, readMaterial, readTexture, missing);
        var materials = glb.Materials;
        var nodes = new List<object> { new() };
        var children = brushes.Select(brush => glb.Mesh(brush.Path) is int mesh ? Node(brush, mesh) : (int?)null).OfType<int>().ToArray();
        Array.ForEach(props.ToArray(), prop => glb.Mesh(prop));
        nodes[FIRST] = new { name = level, children, extras = new { boomBrushLayout = LAYOUT_SCHEMA, boomLighting = light?.ToJson() } };
        var document = new { asset = new { version = GLTF }, scene = FIRST, scenes = new[] { new { name = level, nodes = new[] { FIRST } } },
            nodes, meshes = glb.Meshes, materials = materials.Materials, accessors = glb.Accessors, bufferViews = glb.Views, buffers = new[] { new { byteLength = binary.Length } },
            images = materials.Images.Count == EMPTY ? null : materials.Images, textures = materials.Textures.Count == EMPTY ? null : materials.Textures,
            extensionsUsed = materials.HasDds ? new[] { DDS_EXTENSION } : null, extensionsRequired = materials.HasDds ? new[] { DDS_EXTENSION } : null };
        using var json = new MemoryStream();
        JsonSerializer.Serialize(json, document, BindRigMaterials.JsonOptions);
        GlbContainer.Write(output, json, binary);

        int Node(Brush brush, int mesh)
        {
            nodes.Add(new { name = brush.Entity, mesh, matrix = LyricSceneGlb.Components(brush.Transform), extras = new { boomBrush = new
                { min = LyricSceneGlb.Components(brush.Minimum), max = LyricSceneGlb.Components(brush.Maximum), layer = brush.Layer } } });
            return nodes.Count - LAST;
        }
    }
}
