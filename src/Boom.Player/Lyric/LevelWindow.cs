using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Display.Hud;
using Boom.Remake.Display.Scene;
using Boom.Remake.Engine.Lyric;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player.Lyric;

public readonly record struct LevelPlayback(int Ticks, string Level, int Rings, int LevelChanges, LyricEnd End);

public static unsafe class LevelWindow
{
    private enum Poll { Empty, Quit, More }
    private const ulong STEP_NS = 1_000_000_000UL / RoadChase.HERTZ, MOST_STEPS = 5, NO_LAG = 0;
    private const int FIRST_FRAME = 0, NEXT_FRAME = 1, FIRST_STEP = 0;

    public static LevelStage Load(LocalBundleReader bundle, string level)
    {
        using var data = new MemoryStream(bundle.Read(LevelStage.AssetId(level)), writable: false);
        return LevelStage.Read(data);
    }

    public static LevelPlayback Play(PlayWindow window, LocalBundleReader bundle, string level, int savepoint)
    {
        LevelSession.Check(bundle.Contains, level);
        var session = new LevelSession(name => Load(bundle, name), level, savepoint);
        using var gpu = new VulkanDevice(window.Handle);
        using var hud = LyricHud.Font(id => bundle.TryRead(id, out var bytes) ? bytes : null) is {} font ? new HudRenderer(gpu, font) : null;
        using var pad = new LevelGamepad(window.Handle);
        var keys = new LevelKeyboard(window.Handle);
        var controls = new LyricControls(pad, keys);
        var shown = session.Level;
        var visuals = LevelSession.Visuals(bundle.Read, shown);
        var renderer = new SceneRenderer(gpu, visuals.Geometry);
        var end = LyricEnd.Left;
        var clock = SDL_GetTicksNS();
        var lag = NO_LAG;
        try
        {
            Enumerable.InfiniteSequence(FIRST_FRAME, NEXT_FRAME).First(_ => Frame());
        }
        finally
        {
            renderer.Dispose();
        }

        return new(session.Ticks, session.Level, session.Travel.Rings, session.Travel.Trail.Length, end);

        bool Frame()
        {
            var closed = Enumerable.InfiniteSequence(FIRST_FRAME, NEXT_FRAME).Select(_ => _Poll(window, pad, keys)).First(poll => poll != Poll.More) == Poll.Quit;
            if (closed || controls.Leave)
            {
                end = closed ? LyricEnd.Closed : LyricEnd.Left;
                return true;
            }

            var now = SDL_GetTicksNS();
            lag = Math.Min(lag + now - clock, STEP_NS * MOST_STEPS);
            clock = now;
            Array.ForEach(Enumerable.Range(FIRST_STEP, (int)(lag / STEP_NS)).ToArray(), _ =>
            {
                session.Step(controls.Arena());
                controls.FinishStep();
            });
            lag %= STEP_NS;
            if (!string.Equals(shown, session.Level, StringComparison.OrdinalIgnoreCase))
            {
                renderer.Dispose();
                shown = session.Level;
                visuals = LevelSession.Visuals(bundle.Read, shown);
                renderer = new SceneRenderer(gpu, visuals.Geometry);
                clock = SDL_GetTicksNS();
                lag = NO_LAG;
            }

            gpu.Present((commands, target, width, height) =>
            {
                var instances = visuals.Frame(renderer, session);
                var view = LyricCamera.Look(session.Camera, width / (float)height, visuals.Light);
                renderer.Render(commands, target, width, height, view, instances);
                hud?.Render(commands, target, width, height, LyricHud.Quads(hud.Font, session.Travel.Rings, width, height));
            });
            return false;
        }
    }

    private static Poll _Poll(PlayWindow window, LevelGamepad pad, LevelKeyboard keys)
    {
        SDL_Event evt;
        if (!SDL_PollEvent(&evt))
            return Poll.Empty;

        pad.Handle(evt);
        keys.Handle(evt);
        return PlayWindow.Quit(evt, window) ? Poll.Quit : Poll.More;
    }
}
