using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Display.Hud;
using Boom.Remake.Display.Scene;
using Boom.Remake.Engine.Lyric;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player.Lyric;

public enum LyricEnd { Left, Closed }
public readonly record struct LyricPlayback(int Ticks, OpeningPhase Phase, LyricEnd End, string? Music, string? AudioError = null);

public static unsafe class LyricWindow
{
    private enum Poll { Empty, Quit, More }
    private const ulong STEP_NS = 1_000_000_000UL / RoadChase.HERTZ, MOST_STEPS = 5, NO_LAG = 0;
    private const int FIRST_FRAME = 0, NEXT_FRAME = 1, FIRST_STEP = 0;

    public static LyricPlayback Play(PlayWindow window, LocalBundleReader bundle)
    {
        using var data = new MemoryStream(bundle.Read(OpeningStage.ASSET_ID), writable: false);
        var session = new LyricSession(OpeningStage.Read(data));
        var visuals = new LyricVisuals(bundle.Read);
        using var gpu = new VulkanDevice(window.Handle);
        using var renderer = new SceneRenderer(gpu, visuals.Geometry);
        using var hud = LyricHud.Font(id => bundle.TryRead(id, out var bytes) ? bytes : null) is {} font ? new HudRenderer(gpu, font) : null;
        var tips = LyricTips.Read(id => bundle.TryRead(id, out var bytes) ? bytes : null);
        using var music = new LevelMusic(id => bundle.TryRead(id, out var wave) ? wave : null, LyricMusic.Tracks);
        using var pad = new LevelGamepad(window.Handle);
        var keys = new LevelKeyboard(window.Handle);
        var controls = new LyricControls(pad, keys);
        var prompts = new LyricPromptDevice(pad.Connected);
        var end = LyricEnd.Left;
        var clock = SDL_GetTicksNS();
        var lag = NO_LAG;
        Enumerable.InfiniteSequence(FIRST_FRAME, NEXT_FRAME).First(_ => Frame());
        return new(session.Ticks, session.Run.Phase, end, music.Playing, music.DeviceError);

        bool Frame()
        {
            var closed = Enumerable.InfiniteSequence(FIRST_FRAME, NEXT_FRAME).Select(_ => _Poll(window, pad, keys, prompts)).First(poll => poll != Poll.More) == Poll.Quit;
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
                session.Step(controls.Chase(), controls.Arena());
                controls.FinishStep();
            });
            lag %= STEP_NS;
            music.Update(session.Run.Music);
            gpu.Present((commands, target, width, height) =>
            {
                var instances = visuals.Frame(renderer, session);
                var view = LyricCamera.Look(session.Camera, width / (float)height, visuals.Light);
                renderer.Render(commands, target, width, height, view, instances);
                hud?.Overlay(commands, target, width, height, LyricHud.Quads(hud.Font, session.RingCount, tips, session.Tip, prompts.Gamepad, width, height));
            });
            return false;
        }
    }

    private static Poll _Poll(PlayWindow window, LevelGamepad pad, LevelKeyboard keys, LyricPromptDevice prompts)
    {
        SDL_Event evt;
        if (!SDL_PollEvent(&evt))
            return Poll.Empty;

        pad.Handle(evt);
        keys.Handle(evt);
        prompts.Handle(evt, pad, keys);
        return PlayWindow.Quit(evt, window) ? Poll.Quit : Poll.More;
    }
}
