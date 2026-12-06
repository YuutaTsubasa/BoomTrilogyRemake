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
    private const int FIRST = 0;
    private const float STILL = 0f;

    public static bool TryTicks(string text, out int ticks) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out ticks);

    public static bool TryHero(string text, out LyricHero hero)
    {
        var name = Enum.GetNames<LyricHero>().FirstOrDefault(name => name.Equals(text, StringComparison.OrdinalIgnoreCase));
        hero = name == null ? LyricHero.Sonic : Enum.Parse<LyricHero>(name);
        return name != null;
    }

    public static LyricSession Prepare(OpeningStage stage, int ticks, LyricHero hero)
    {
        var switches = (int)hero;
        if (ticks < switches)
            throw new InvalidDataException($"Selecting {hero} takes {switches} arena ticks; capture at tick {switches} or later.");

        var session = new LyricSession(stage);
        session.Advance(ticks - switches);
        Enumerable.Range(FIRST, switches).Aggregate(session, (playing, _) =>
        {
            playing.Step(default, new ArenaInput(STILL, STILL, STILL, Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: true));
            return playing;
        });
        return session.Hero == hero ? session
            : throw new InvalidDataException($"{hero} needs the {switches} ticks before tick {ticks} in the arena with input enabled; pick a later arena tick.");
    }

    public static void Run(LocalBundleReader bundle, int ticks, string output, LyricHero hero = LyricHero.Sonic)
    {
        using var data = new MemoryStream(bundle.Read(OpeningStage.ASSET_ID), writable: false);
        var session = Prepare(OpeningStage.Read(data), ticks, hero);
        var run = session.Run;

        if (!SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO))
            throw new IOException(SDL_GetError());

        try
        {
            using var gpu = new VulkanDevice(null);
            var visuals = new LyricVisuals(bundle.Read);
            using var renderer = new SceneRenderer(gpu, visuals.Geometry);
            using var hud = LyricHud.Font(id => bundle.TryRead(id, out var bytes) ? bytes : null) is {} font ? new HudRenderer(gpu, font) : null;
            var tips = LyricTips.Read(id => bundle.TryRead(id, out var bytes) ? bytes : null);
            var view = LyricCamera.Look(session.Camera, WIDTH / (float)HEIGHT, visuals.Light);
            var instances = visuals.Frame(renderer, session);
            var pixels = SceneCapture.Rgba(gpu, WIDTH, HEIGHT, (commands, texture, width, height) =>
            {
                renderer.Render(commands, texture, width, height, view, instances);
                hud?.Render(commands, texture, width, height, LyricHud.Quads(hud.Font, session.RingCount, tips, session.Tip, false, width, height));
            });
            SceneCapture.SavePng(pixels, (int)WIDTH, (int)HEIGHT, output);
            Console.WriteLine($"Tick {session.Ticks}, {run.Phase}, {session.Hero} ({session.Clip}): feet {run.Feet}, {instances.Length} instances, {session.RingCount} rings, {visuals.Geometry.Vertices.Count} vertices, {visuals.Geometry.Textures.Count} textures.");
        }
        finally { SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO); }
    }
}
