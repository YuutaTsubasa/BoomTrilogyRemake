using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Display.Scene;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal static unsafe class StaticSceneCapture
{
    public const string COMMAND = "capture-static-scene";
    public const string PLANAR = "--planar-stage";
    public const string USAGE = "capture-static-scene <local.boomassets> <scene asset ID> <out.png> [--planar-stage <stage.json>]";
    private const uint WIDTH = PlanarPreviewCamera.WIDTH, HEIGHT = PlanarPreviewCamera.HEIGHT;
    private const int FIRST = 0, NO_MATERIAL = -1;
    private const byte ADDITIVE = 3;
    private const float HALF = .5f, MIN_RADIUS = .1f, FIELD = MathF.PI / 3f, MIN_DEPTH = .01f, FRAME_FRACTION = .9f;
    private const float ELEVATION = .25f, NO_CUTOUT = 0f, ASPECT = WIDTH / (float)HEIGHT;
    private const bool IS_DDS = false;
    private const string UNFRAMEABLE = "Static scene camera cannot frame the geometry.";
    private const string MATERIAL = "geometry", TEXTURE_PREFIX = "static-texture-";
    private static readonly Vector3 BACK = Vector3.Normalize(Vector3.UnitZ + Vector3.UnitY * ELEVATION), UP = Vector3.Cross(BACK, Vector3.UnitX);
    private static readonly float FRAMED_TANGENT = MathF.Tan(FIELD * HALF) * FRAME_FRACTION;
    private static readonly SurfaceLook UNLIT = new(NO_CUTOUT, Lit: false, SceneComposite.Opaque, Vector4.One, new(Vector2.One, NO_CUTOUT, NO_CUTOUT));

    public static void Run(string path, string id, string output, string? stagePath = null)
    {
        using var bundle = new LocalBundleReader(path);
        var scene = StaticGlbScene.Read(id, bundle.Read(id));
        var (view, clip) = stagePath is null ? (_View(scene), (SDL.SDL_Rect?)null) : _PlanarView(scene, stagePath);
        var geometry = new SceneGeometry();
        var textures = _Textures(scene.Materials);
        var lighting = scene.Placements.Select(node => node.LightMask).Distinct()
            .ToDictionary(mask => mask, mask => _Lighting(scene.Lights, mask));
        var hasLights = lighting.Values.Any(light => light.HasValue);
        var surfaces = Array.ConvertAll(scene.Materials, material => _Surface(material, hasLights));
        var models = scene.Meshes.Select(mesh => geometry.Add(mesh.Select(part => _Part(part, textures)).ToArray(),
            part => part.Slot == NO_MATERIAL ? UNLIT : surfaces[part.Slot])).ToArray();
        var instances = scene.Placements.Select(node => new SceneInstance(models[node.Mesh], node.Transform, lighting[node.LightMask])).ToArray();

        if (!SDL_InitSubSystem(SDL.SDL_InitFlags.SDL_INIT_VIDEO))
            throw new IOException(SDL_GetError());

        try
        {
            using var gpu = new VulkanDevice(null);
            using var renderer = new SceneRenderer(gpu, geometry);
            var rgba = SceneCapture.Rgba(gpu, WIDTH, HEIGHT, (commands, target, width, height) =>
                renderer.Render(commands, target, width, height, view, instances, sortTransparent: true, clip));
            SceneCapture.SavePng(rgba, (int)WIDTH, (int)HEIGHT, output);
            Console.WriteLine($"{id}: {instances.Length} placements, {models.Length} meshes, {WIDTH}x{HEIGHT}.");
        }
        finally
        {
            SDL_QuitSubSystem(SDL.SDL_InitFlags.SDL_INIT_VIDEO);
        }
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

    private static IEnumerable<Vector3> _WorldPoints(StaticGlbScene scene)
    {
        var points = scene.Meshes.Select(mesh => mesh.SelectMany(part => part.Indices.Distinct()
            .Select(index => part.Vertices[index].Position)).ToArray()).ToArray();
        return scene.Placements.SelectMany(node => points[node.Mesh].Select(point => Vector3.Transform(point, node.Transform)));
    }

    private static (SceneView View, SDL.SDL_Rect Clip) _PlanarView(StaticGlbScene scene, string stagePath)
    {
        using var data = File.OpenRead(stagePath);
        var stage = PlanarStageDefinition.Read(data);
        var camera = PlanarPreviewCamera.Create(stage.View, stage.CameraHeight);
        var frame = camera.Follow(stage.Spawn + Vector2.UnitY * (stage.Body.Height * HALF));
        var view = PlanarCaptureView.Create(frame, _WorldPoints(scene));
        return (view, camera.Clip());
    }

    private static SceneView _View(StaticGlbScene scene)
    {
        var world = _WorldPoints(scene);
        var bounds = world.Aggregate((Min: new Vector3(float.PositiveInfinity), Max: new Vector3(float.NegativeInfinity)),
            (box, point) => (Vector3.Min(box.Min, point), Vector3.Max(box.Max, point)));
        var center = bounds.Min * HALF + bounds.Max * HALF;
        var radius = MathF.Max(MIN_RADIUS, (bounds.Max * HALF - bounds.Min * HALF).Length());
        if (!_Finite(center) || !float.IsFinite(radius))
            throw new InvalidDataException("Static scene has no finite bounds.");

        var near = radius * MIN_DEPTH;
        var distance = world.Max(point => _Distance(point - center, near));
        var eye = center + BACK * distance;
        var far = distance + radius + radius;
        if (!_Finite(eye) || eye == center || !float.IsFinite(far + far))
            throw new InvalidDataException(UNFRAMEABLE);

        var view = Matrix4x4.CreateLookAt(eye, center, Vector3.UnitY);
        var target = Vector3.Transform(center, view);
        if (!_Finite(target) || target.Z >= -near || target.Z <= -far)
            throw new InvalidDataException(UNFRAMEABLE);

        var projection = Matrix4x4.CreatePerspectiveFieldOfView(FIELD, ASPECT, near, far);
        var viewProjection = view * projection;
        if (world.Any(point => !_InFrame(Vector4.Transform(point, viewProjection))))
            throw new InvalidDataException(UNFRAMEABLE);

        var light = new SceneLight(Vector3.One, Vector3.UnitZ, Vector3.Zero, Vector3.Zero, far, far + far);
        return new(view, projection, eye, light, Vector4.UnitW);
    }

    private static float _Distance(Vector3 offset, float near)
    {
        var horizontal = MathF.Abs(offset.X) / (FRAMED_TANGENT * ASPECT);
        var vertical = MathF.Abs(Vector3.Dot(offset, UP)) / FRAMED_TANGENT;
        return Vector3.Dot(offset, BACK) + MathF.Max(near + near, MathF.Max(horizontal, vertical));
    }

    private static bool _InFrame(Vector4 clip) =>
        clip.W is > FIRST and < float.PositiveInfinity
        && MathF.Abs(clip.X) <= clip.W && MathF.Abs(clip.Y) <= clip.W && clip.Z >= FIRST && clip.Z <= clip.W;

    private static bool _Finite(Vector3 vector) => float.IsFinite(vector.X) && float.IsFinite(vector.Y) && float.IsFinite(vector.Z);
}
