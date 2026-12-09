using System.Diagnostics;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal static unsafe class PlanarRunWindow
{
    private enum Poll { Empty, Closed, More }
    private const int FIRST = 0, NEXT = 1, MAX_STEPS = 5;
    private static readonly TimeSpan FRAME_INTERVAL = TimeSpan.FromSeconds(1d / FixedStepClock.STEPS_PER_SECOND);

    public static MenuPlayEnd Play(PlayWindow window, CrystalAdventureRun run, Action<CrystalAdventureRun> present)
    {
        var previous = Stopwatch.GetTimestamp();
        return Play(window, run, Present, Elapsed);

        void Present(CrystalAdventureRun current)
        {
            present(current);
            var remaining = FRAME_INTERVAL - Stopwatch.GetElapsedTime(previous);
            if (current.Clear.HasValue || remaining <= TimeSpan.Zero)
                return;

            Thread.Sleep(remaining);
        }

        TimeSpan Elapsed()
        {
            var now = Stopwatch.GetTimestamp();
            var duration = Stopwatch.GetElapsedTime(previous, now);
            previous = now;
            return duration;
        }
    }

    internal static MenuPlayEnd Play(PlayWindow window, CrystalAdventureRun run, Action<CrystalAdventureRun> present,
        Func<TimeSpan> elapsed)
    {
        using var pad = new LevelGamepad(window.Handle);
        var keys = new LevelKeyboard(window.Handle);
        var controls = new PlanarControls(pad, keys);
        var clock = new FixedStepClock();
        return Enumerable.InfiniteSequence(FIRST, NEXT).Select(_ => Frame()).First(end => end.HasValue).GetValueOrDefault();

        MenuPlayEnd? Frame()
        {
            var poll = Enumerable.InfiniteSequence(FIRST, NEXT).Select(_ => _Poll(window, pad, keys)).First(result => result != Poll.More);
            if (poll == Poll.Closed)
                return MenuPlayEnd.Leave;

            if (controls.Leave)
                return MenuPlayEnd.ReturnToFiles;

            clock.AddFrame(elapsed(), MAX_STEPS);
            var cleared = Enumerable.Range(FIRST, clock.TakePendingSteps()).Any(_ =>
            {
                run.Step(controls.TakeStep());
                return run.Clear.HasValue;
            });
            present(run);
            return cleared ? MenuPlayEnd.ReturnToFiles : null;
        }
    }

    private static Poll _Poll(PlayWindow window, LevelGamepad pad, LevelKeyboard keys)
    {
        SDL_Event evt;
        if (!SDL_PollEvent(&evt))
            return Poll.Empty;

        keys.Handle(evt);
        pad.Handle(evt);
        return PlayWindow.Quit(evt, window) ? Poll.Closed : Poll.More;
    }
}
