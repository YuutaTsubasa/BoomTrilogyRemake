using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Assets;

public readonly record struct Brush(string Path, Vector3 Minimum, Vector3 Maximum, Matrix4x4 Transform, int Layer = Brush.BASE_LAYER)
{
    public const int BASE_LAYER = 0;
    public string? Entity { get; init; }
}
public readonly record struct LyricSceneAsset(IReadOnlyDictionary<string, CryPart[]> Meshes, Brush[]? Brushes)
{
    public LyricSceneLight? Light { get; init; }
}

internal static class LyricBrushLayout
{
    private const string SCENES = "scenes", ACTIVE_SCENE = "scene", NODES = "nodes", CHILDREN = "children", EXTRAS = "extras";
    private const string LAYOUT = "boomBrushLayout", BOUNDS = "boomBrush";
    private const string MESHES = "meshes", MESH = "mesh", NAME = "name", MATRIX = "matrix", LAYER = "layer", MIN = "min", MAX = "max";
    private const int FIRST = 0, ONE_ROOT = 1, VERSION = 1;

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

        var names = root.GetProperty(MESHES).Items().Select(mesh => mesh.GetProperty(NAME).GetString()).ToArray();
        var entries = nodes.Items();
        return level.GetProperty(CHILDREN).Items().Select(child => entries[child.GetInt32()])
            .Select<JsonElement, Brush?>(node =>
            {
                if (!node.TryGetProperty(EXTRAS, out var properties) || !properties.TryGetProperty(BOUNDS, out var brush))
                    return null;

                var path = names[node.GetProperty(MESH).GetInt32()] ?? throw new InvalidDataException("Missing brush model.");
                var min = GlbData.Packed<Vector3>(brush.GetProperty(MIN));
                var max = GlbData.Packed<Vector3>(brush.GetProperty(MAX));
                if (Vector3.Min(min, max) != min)
                    throw new InvalidDataException("Inverted bounds for " + path);

                return new Brush(path, min, max, GlbData.Packed<Matrix4x4>(node.GetProperty(MATRIX)), brush.GetProperty(LAYER).GetInt32())
                    { Entity = node.TryGetProperty(NAME, out var entity) ? entity.GetString() : null };
            }).OfType<Brush>().ToArray();
    }
}
