using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display.Scene;

namespace Boom.Remake.Player;

internal static class StaticSceneVisuals
{
    private const int FIRST = 0, NO_MATERIAL = -1;
    private const byte ADDITIVE = 3;
    private const float NO_CUTOUT = 0f;
    private const bool IS_DDS = false;
    private const string MATERIAL = "geometry", TEXTURE_PREFIX = "static-texture-";
    private static readonly SurfaceLook UNLIT = new(NO_CUTOUT, Lit: false, SceneComposite.Opaque, Vector4.One, new(Vector2.One, NO_CUTOUT, NO_CUTOUT));

    public static (SceneGeometry Geometry, SceneInstance[] Instances) Build(StaticGlbScene scene)
    {
        var geometry = new SceneGeometry();
        var textures = _Textures(scene.Materials);
        var lighting = scene.Placements.Select(node => node.LightMask).Distinct()
            .ToDictionary(mask => mask, mask => _Lighting(scene.Lights, mask));
        var hasLights = lighting.Values.Any(light => light.HasValue);
        var surfaces = Array.ConvertAll(scene.Materials, material => _Surface(material, hasLights));
        var models = scene.Meshes.Select(mesh => geometry.Add(mesh.Select(part => _Part(part, textures)).ToArray(),
            part => part.Slot == NO_MATERIAL ? UNLIT : surfaces[part.Slot])).ToArray();
        var instances = scene.Placements.Select(node => new SceneInstance(models[node.Mesh], node.Transform, lighting[node.LightMask])).ToArray();
        return (geometry, instances);
    }

    private static LyricDiffuseImage?[] _Textures(StaticGlbMaterial[] materials)
    {
        var images = materials.Where(material => material.DiffusePng.HasValue)
            .Select(material => material.DiffusePng.GetValueOrDefault()).Distinct()
            .Select((png, index) => new LyricDiffuseImage($"{TEXTURE_PREFIX}{index}", IS_DDS, png))
            .ToDictionary(image => image.Bytes);
        return materials.Select(material => material.DiffusePng is { } png ? images[png] : null).ToArray();
    }

    private static CryPart _Part(StaticGlbPrimitive part, LyricDiffuseImage?[] textures) =>
        new(MATERIAL, part.Material ?? NO_MATERIAL, Array.ConvertAll(part.Vertices, vertex => vertex.Position),
            Array.ConvertAll(part.Vertices, vertex => vertex.Normal), Array.ConvertAll(part.Vertices, vertex => vertex.TexCoord),
            part.Indices, DiffuseImage: part.Material is { } slot ? textures[slot] : null,
            Colors: Array.ConvertAll(part.Vertices, vertex => vertex.Color));

    private static SceneIllumination? _Lighting(StaticSceneLight[] lights, uint mask)
    {
        var selected = lights.Where(light => light.Matches(mask)).ToArray();
        if (selected.Length == FIRST)
            return null;

        var ambient = selected.Where(light => light.Direction == Vector3.Zero)
            .Aggregate(Vector3.Zero, (sum, light) => sum + light.Color);
        var directions = selected.Where(light => light.Direction != Vector3.Zero)
            .Select(light => new SceneDirectionalLight(-light.Direction, light.Color)).ToArray();
        return new SceneIllumination(ambient, directions);
    }

    private static SurfaceLook _Surface(StaticGlbMaterial material, bool hasLights)
    {
        var preview = UNLIT with { CullBack = !material.DoubleSided, Tint = material.Tint, Lit = hasLights && !material.Unlit };
        return material.AlphaMode switch
        {
            StaticGlbAlphaMode.Mask => preview with { Cutout = material.AlphaCutoff },
            StaticGlbAlphaMode.Blend => preview with { Composite = _Composite(material) },
            _ => preview
        };
    }

    private static SceneComposite _Composite(StaticGlbMaterial material) =>
        material.SourceBlendMode == ADDITIVE ? SceneComposite.Additive : SceneComposite.Alpha;

    public static IEnumerable<Vector3> WorldPoints(StaticGlbScene scene)
    {
        var points = scene.Meshes.Select(mesh => mesh.SelectMany(part => part.Indices.Distinct()
            .Select(index => part.Vertices[index].Position)).ToArray()).ToArray();
        return scene.Placements.SelectMany(node => points[node.Mesh].Select(point => Vector3.Transform(point, node.Transform)));
    }
}
