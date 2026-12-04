using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Assets;

public readonly record struct CryPart(string Material, int Slot, Vector3[] Vertices, Vector3[] Normals, Vector2[] Uv, int[] Indices)
{
    public LyricSurface? Surface { get; init; }
    public LyricDiffuseImage? DiffuseImage { get; init; }
}

public static class LyricSceneGeometry
{
    private const string SCENES = "scenes", ACTIVE_SCENE = "scene", NAME = "name";
    private const string MATERIALS = "materials", MESHES = "meshes", PRIMITIVES = "primitives";
    private const string MATERIAL = "material", ATTRIBUTES = "attributes", POSITION = "POSITION";
    private const string NORMAL = "NORMAL", UV = "TEXCOORD_0", INDICES = "indices";
    private const string VEC3 = "VEC3", VEC2 = "VEC2", MODE = "mode";
    private const char SEPARATOR = '/';
    private const int SEPARATOR_LENGTH = 1, TRIANGLES = 4, CORNERS = 3, WHOLE_TRIANGLES = 0;

    public static IReadOnlyDictionary<string, CryPart[]> Read(string level, ReadOnlyMemory<byte> bytes) =>
        GlbData.Open(level, bytes, data => Meshes(level, data));

    public static LyricSceneAsset ReadScene(string level, ReadOnlyMemory<byte> bytes) =>
        GlbData.Open(level, bytes, data => new LyricSceneAsset(Meshes(level, data), LyricBrushLayout.Read(data.Root))
            { Light = LyricSceneLight.Read(data.Root) });

    internal static Dictionary<string, CryPart[]> Meshes(string level, GlbData data)
    {
        var root = data.Root;
        var scene = root.GetProperty(SCENES)[root.GetProperty(ACTIVE_SCENE).GetInt32()];
        if (!string.Equals(scene.GetProperty(NAME).GetString(), level, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("GLB scene does not match " + level);

        var materials = root.GetProperty(MATERIALS).EnumerateArray().ToArray();
        var images = new LyricDiffuseImages(data);
        var vectors = new Dictionary<int, Vector3[]>();
        var coords = new Dictionary<int, Vector2[]>();
        return root.GetProperty(MESHES).EnumerateArray().ToDictionary(Name, mesh =>
            mesh.GetProperty(PRIMITIVES).EnumerateArray().Select(part => Part(Name(mesh), part)).ToArray(), StringComparer.OrdinalIgnoreCase);

        static string Name(JsonElement mesh) => mesh.GetProperty(NAME).GetString() ?? throw new InvalidDataException("Unnamed level mesh.");

        CryPart Part(string model, JsonElement primitive)
        {
            var binding = materials[primitive.GetProperty(MATERIAL).GetInt32()];
            var material = binding.GetProperty(NAME).GetString() ?? throw new InvalidDataException("Missing level material name.");

            var prefix = model + SEPARATOR;
            var separator = material.LastIndexOf(SEPARATOR);
            if (!material.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || separator < prefix.Length
                || !int.TryParse(material.AsSpan(separator + SEPARATOR_LENGTH), NumberStyles.Integer, CultureInfo.InvariantCulture, out var slot))
                throw new InvalidDataException("Invalid material slot for " + model);

            var attributes = primitive.GetProperty(ATTRIBUTES);
            var position = attributes.GetProperty(POSITION);
            var count = data.Count(position);
            var indices = primitive.GetProperty(INDICES);
            var elements = data.Count(indices);
            if (primitive.TryGetProperty(MODE, out var mode) && mode.GetInt32() != TRIANGLES || elements % CORNERS != WHOLE_TRIANGLES)
                throw new InvalidDataException("Expected indexed level triangles.");

            return new(material[prefix.Length..separator], slot, Attribute(vectors, position, VEC3, count),
                Attribute(vectors, attributes.GetProperty(NORMAL), VEC3, count),
                Attribute(coords, attributes.GetProperty(UV), VEC2, count), data.Indices(indices, elements, count))
                { DiffuseImage = images.ForMaterial(binding), Surface = LyricSurface.FromMaterial(binding) };
        }

        T[] Attribute<T>(Dictionary<int, T[]> cache, JsonElement index, string type, int count) where T : unmanaged
        {
            var key = index.GetInt32();
            if (!cache.TryGetValue(key, out var values))
                cache.Add(key, values = data.Read<T>(index, type, GlbData.FLOAT, count));
            if (values.Length != count)
                throw new InvalidDataException("GLB attributes have different vertex counts.");

            return values;
        }
    }
}
