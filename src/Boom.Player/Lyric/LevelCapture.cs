using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Display.Hud;
using Boom.Remake.Display.Scene;
using Boom.Remake.Engine.Lyric;
using static SDL.SDL3;

namespace Boom.Remake.Player.Lyric;

public static unsafe class LevelCapture
{
    public const string RUN = "run";
    private const uint WIDTH = 1280, HEIGHT = 720;
    private const int FIRST = 0;
    private const float FULL = 1f, STILL = 0f;

    public static LevelSession Prepare(Func<string, LevelStage> load, string level, int savepoint, int ticks, bool run)
    {
        var session = new LevelSession(load, level, savepoint);
        var input = new ArenaInput(run ? FULL : STILL, STILL, STILL, Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false);
        Enumerable.Range(FIRST, ticks).Aggregate(session, (playing, _) =>
        {
            playing.Step(input);
            return playing;
        });
        return session;
    }

    public static void Run(LocalBundleReader bundle, string level, int savepoint, int ticks, bool run, string output)
    {
        LevelSession.Check(bundle.Contains, level);
        var session = Prepare(name => LevelWindow.Load(bundle, name), level, savepoint, ticks, run);
        if (!SDL_InitSubSystem(SDL.SDL_InitFlags.SDL_INIT_VIDEO))
            throw new IOException(SDL_GetError());

        try
        {
            using var gpu = new VulkanDevice(null);
            var visuals = LevelSession.Visuals(bundle.Read, session.Level);
            using var renderer = new SceneRenderer(gpu, visuals.Geometry);
            using var hud = LyricHud.Font(id => bundle.TryRead(id, out var bytes) ? bytes : null) is {} font ? new HudRenderer(gpu, font) : null;
            var view = LyricCamera.Look(session.Camera, WIDTH / (float)HEIGHT, visuals.Light);
            var instances = visuals.Frame(renderer, session);
            var pixels = SceneCapture.Rgba(gpu, WIDTH, HEIGHT, (commands, texture, width, height) =>
            {
                renderer.Render(commands, texture, width, height, view, instances);
                hud?.Render(commands, texture, width, height, LyricHud.Quads(hud.Font, session.Travel.Rings, width, height));
            });
            SceneCapture.SavePng(pixels, (int)WIDTH, (int)HEIGHT, output);
            Console.WriteLine($"Tick {session.Ticks}, {session.Level} ({session.Travel.Trail.Length} level changes), {session.Player.Hero} ({session.Clip}): feet {session.Player.Feet}, {session.Travel.Rings} rings, {instances.Length} instances.");
        }
        finally { SDL_QuitSubSystem(SDL.SDL_InitFlags.SDL_INIT_VIDEO); }
    }
}
