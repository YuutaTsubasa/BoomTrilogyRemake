using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Display.Scene;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal static unsafe class StaticSceneCapture
{
    public const string COMMAND = "capture-static-scene";
    public const string PLANAR = "--planar-stage", BUNDLED_PLANAR = "--planar-stage-asset";
    public const string USAGE = "capture-static-scene <local.boomassets> <scene asset ID> <out.png> [--planar-stage <stage.json>]"
        + " | capture-static-scene <local.boomassets> <out.png> --planar-stage-asset <stage asset ID>";
    private const uint WIDTH = PlanarPreviewCamera.WIDTH, HEIGHT = PlanarPreviewCamera.HEIGHT;
    private const int FIRST = 0;
    private const float HALF = .5f, MIN_RADIUS = .1f, FIELD = MathF.PI / 3f, MIN_DEPTH = .01f, FRAME_FRACTION = .9f;
    private const float ELEVATION = .25f, ASPECT = WIDTH / (float)HEIGHT;
    private const string UNFRAMEABLE = "Static scene camera cannot frame the geometry.";
    private static readonly Vector3 BACK = Vector3.Normalize(Vector3.UnitZ + Vector3.UnitY * ELEVATION), UP = Vector3.Cross(BACK, Vector3.UnitX);
    private static readonly float FRAMED_TANGENT = MathF.Tan(FIELD * HALF) * FRAME_FRACTION;

    internal static bool IsOutput(string path) => !string.IsNullOrWhiteSpace(path) && path is not (PLANAR or BUNDLED_PLANAR);

    public static void Run(string path, string id, string output, string? stagePath = null)
    {
        using var bundle = new LocalBundleReader(path);
        _Run(bundle, id, output, stagePath is null ? null : _ReadStage(stagePath));
    }

    public static void RunBundledStage(string path, string stageId, string output)
    {
        using var bundle = new LocalBundleReader(path);
        var stage = MenuCommands.LoadBundledStage(bundle, stageId);
        var sceneId = stage.SceneAsset ?? throw new InvalidDataException("The bundled stage does not declare a sceneAsset.");
        _Run(bundle, sceneId, output, stage);
    }

    private static void _Run(LocalBundleReader bundle, string id, string output, PlanarStageDefinition? stage)
    {
        var scene = StaticGlbScene.Read(id, bundle.Read(id));
        var (view, clip) = stage is {} supplied ? _PlanarView(scene, supplied) : (_View(scene), (SDL.SDL_Rect?)null);
        var (geometry, instances) = StaticSceneVisuals.Build(scene);

        if (!SDL_InitSubSystem(SDL.SDL_InitFlags.SDL_INIT_VIDEO))
            throw new IOException(SDL_GetError());

        try
        {
            using var gpu = new VulkanDevice(null);
            using var renderer = new SceneRenderer(gpu, geometry);
            var rgba = SceneCapture.Rgba(gpu, WIDTH, HEIGHT, (commands, target, width, height) =>
                renderer.Render(commands, target, width, height, view, instances, sortTransparent: true, clip));
            SceneCapture.SavePng(rgba, (int)WIDTH, (int)HEIGHT, output);
            Console.WriteLine($"{id}: {instances.Length} placements, {geometry.Models.Count} meshes, {WIDTH}x{HEIGHT}.");
        }
        finally
        {
            SDL_QuitSubSystem(SDL.SDL_InitFlags.SDL_INIT_VIDEO);
        }
    }

    private static PlanarStageDefinition _ReadStage(string path)
    {
        using var data = File.OpenRead(path);
        return PlanarStageDefinition.Read(data);
    }

    private static (SceneView View, SDL.SDL_Rect Clip) _PlanarView(StaticGlbScene scene, PlanarStageDefinition stage)
    {
        var camera = PlanarPreviewCamera.Create(stage.View, stage.CameraHeight);
        var frame = camera.Follow(stage.Spawn + Vector2.UnitY * (stage.Body.Height * HALF));
        var depth = PlanarSceneDepth.From(StaticSceneVisuals.WorldPoints(scene));
        var view = PlanarCaptureView.Create(frame, depth, (int)WIDTH, (int)HEIGHT);
        return (view, camera.Clip());
    }

    private static SceneView _View(StaticGlbScene scene)
    {
        var world = StaticSceneVisuals.WorldPoints(scene);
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
