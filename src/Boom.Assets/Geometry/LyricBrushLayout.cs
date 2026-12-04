using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Boom.Remake.Assets;

public sealed record Brush(string Path, Vector3 Minimum, Vector3 Maximum, Matrix4x4 Transform, int Layer = Brush.BASE_LAYER)
{
    public const int BASE_LAYER = 0;
}
public sealed record LyricSceneAsset(IReadOnlyDictionary<string, CryPart[]> Meshes, Brush[]? Brushes);

internal static class LyricBrushLayout
{
    private const string SCENES = "scenes", ACTIVE_SCENE = "scene", NODES = "nodes", CHILDREN = "children", EXTRAS = "extras";
    private const string LAYOUT = "boomBrushLayout", BOUNDS = "boomBrush";
    private const string MESHES = "meshes", MESH = "mesh", NAME = "name", MATRIX = "matrix", LAYER = "layer", MIN = "min", MAX = "max";
    private const int FIRST = 0, ONE_ROOT = 1, VERSION = 1, FLOAT_BYTES = sizeof(float);

    public static Brush[]? Read(JsonElement root)
    {
        var nodes = root.GetProperty(NODES);
        var roots = root.GetProperty(SCENES)[root.GetProperty(ACTIVE_SCENE).GetInt32()].GetProperty(NODES);
        if (roots.GetArrayLength() != ONE_ROOT)
            return null;

        var level = nodes[roots[FIRST].GetInt32()];
        if (!level.TryGetProperty(EXTRAS, out var extras) || !extras.TryGetProperty(LAYOUT, out var layout))
            return null;

        if (layout.GetInt32() != VERSION)
            throw new InvalidDataException("Unsupported Wii U brush layout.");

        var names = root.GetProperty(MESHES).EnumerateArray().Select(mesh => mesh.GetProperty(NAME).GetString()).ToArray();
        var entries = nodes.EnumerateArray().ToArray();
        return level.GetProperty(CHILDREN).EnumerateArray().Select(child => entries[child.GetInt32()])
            .Select(node =>
            {
                if (!node.TryGetProperty(EXTRAS, out var properties) || !properties.TryGetProperty(BOUNDS, out var brush))
                    return null;

                var path = names[node.GetProperty(MESH).GetInt32()] ?? throw new InvalidDataException("Missing brush model.");
                var min = _Vector<Vector3>(brush.GetProperty(MIN));
                var max = _Vector<Vector3>(brush.GetProperty(MAX));
                if (Vector3.Min(min, max) != min)
                    throw new InvalidDataException("Inverted bounds for " + path);

                return new Brush(path, min, max, _Vector<Matrix4x4>(node.GetProperty(MATRIX)), brush.GetProperty(LAYER).GetInt32());
            }).OfType<Brush>().ToArray();
    }

    private static T _Vector<T>(JsonElement value) where T : unmanaged
    {
        var values = value.EnumerateArray().Select(item => item.GetSingle()).ToArray();
        if (values.Length != System.Runtime.CompilerServices.Unsafe.SizeOf<T>() / FLOAT_BYTES || !values.All(float.IsFinite))
            throw new InvalidDataException("Invalid brush transform or bounds.");

        return MemoryMarshal.Cast<float, T>(values)[FIRST];
    }
}
