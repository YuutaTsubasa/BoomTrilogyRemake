using System.Globalization;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Display.Hud;
using Boom.Remake.Display.Scene;
using Boom.Remake.Engine.Lyric;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player.Lyric;

public static unsafe class LyricCapture
{
    private const uint WIDTH = 1280, HEIGHT = 720;

    public static bool TryTicks(string text, out int ticks) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out ticks);

    public static void Run(LocalBundleReader bundle, int ticks, string output)
    {
        using var data = new MemoryStream(bundle.Read(OpeningStage.ASSET_ID), writable: false);
        var session = new LyricSession(OpeningStage.Read(data));
        session.Advance(ticks);
        var run = session.Run;

        if (!SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO))
            throw new IOException(SDL_GetError());

        try
        {
            using var gpu = new VulkanDevice(null);
            var visuals = new LyricVisuals(bundle.Read);
            using var renderer = new SceneRenderer(gpu, visuals.Geometry);
            using var hud = LyricHud.Font(id => bundle.TryRead(id, out var bytes) ? bytes : null) is {} font ? new HudRenderer(gpu, font) : null;
            var (eye, target) = session.Camera;
            var view = LyricCamera.Look(eye, target, WIDTH / (float)HEIGHT, visuals.Light);
            var instances = visuals.Frame(renderer, session);
            var pixels = SceneCapture.Rgba(gpu, WIDTH, HEIGHT, (commands, texture, width, height) =>
            {
                renderer.Render(commands, texture, width, height, view, instances);
                hud?.Render(commands, texture, width, height, LyricHud.Quads(hud.Font, session.RingCount, width, height));
            });
            SceneCapture.SavePng(pixels, (int)WIDTH, (int)HEIGHT, output);
            Console.WriteLine($"Tick {run.Chase.State.Tick}, {run.Phase}: feet {run.Feet}, {instances.Length} instances, {session.RingCount} rings, {visuals.Geometry.Vertices.Count} vertices, {visuals.Geometry.Textures.Count} textures.");
        }
        finally { SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO); }
    }
}
