using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Display.Scene;
using Boom.Remake.Engine.Lyric;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player.Lyric;

internal static unsafe class LyricCapture
{
    private const uint WIDTH = 1280, HEIGHT = 720;
    private const int START = 0;
    private const string RUN = "run_fast";

    public static void Run(LocalBundleReader bundle, int ticks, string output)
    {
        using var data = new MemoryStream(bundle.Read(OpeningStage.ASSET_ID), writable: false);
        var run = new OpeningRun(OpeningStage.Read(data));
        var forward = Vector3.UnitY;
        Array.ForEach(Enumerable.Range(START, ticks).ToArray(), _ =>
        {
            run.FinishMovie();
            var before = run.Feet;
            run.Step(default, default);
            var moved = run.Feet - before;
            if (run.Phase == OpeningPhase.Chase && moved.LengthSquared() > float.Epsilon)
                forward = Vector3.Normalize(moved);
        });

        if (!SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO))
            throw new IOException(SDL_GetError());

        try
        {
            using var gpu = new VulkanDevice(null);
            var visuals = new LyricVisuals(bundle.Read);
            using var renderer = new SceneRenderer(gpu, visuals.Geometry);
            var arena = run.Arena;
            var heading = arena?.Player.Heading ?? MathF.Atan2(forward.X, forward.Y);
            renderer.Pose(visuals.Sonic, visuals.SonicVertices(RUN, ticks / (float)RoadChase.HERTZ));
            var (eye, target) = arena != null ? LyricCamera.Arena(run.Feet, heading) : LyricCamera.Chase(run.Feet, forward);
            var view = LyricCamera.Look(eye, target, WIDTH / (float)HEIGHT, visuals.Light);
            var instances = visuals.Scenery.Append(new SceneInstance(visuals.Sonic, LyricVisuals.Placement(run.Feet, heading))).ToArray();
            var pixels = SceneCapture.Rgba(gpu, WIDTH, HEIGHT, (commands, texture, width, height) =>
                renderer.Render(commands, texture, width, height, view, instances));
            SceneCapture.SavePng(pixels, (int)WIDTH, (int)HEIGHT, output);
            Console.WriteLine($"Tick {run.Chase.State.Tick}, {run.Phase}: feet {run.Feet}, {instances.Length} instances, {visuals.Geometry.Vertices.Count} vertices, {visuals.Geometry.Textures.Count} textures.");
        }
        finally { SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO); }
    }
}
