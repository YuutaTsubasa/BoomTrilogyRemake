using System.Numerics;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Player.Lyric;

public sealed class LyricSession(OpeningRun run)
{
    public const string CHASE_CLIP = "run_fast", ARENA_RUN_CLIP = "run_16", ARENA_IDLE_CLIP = "combat_idle";
    private const float STILL = 1e-6f;
    private const int FIRST = 0;
    public OpeningRun Run => run;
    public Vector3 Forward { get; private set; } = Vector3.UnitY;
    public int Ticks { get; private set; }
    public bool Moving { get; private set; }
    public float Seconds => Ticks / (float)RoadChase.HERTZ;
    public float Heading => run.Arena?.Player.Heading ?? MathF.Atan2(Forward.X, Forward.Y);
    public string Clip => run.Phase == OpeningPhase.Chase
        ? CHASE_CLIP
        : Moving
            ? ARENA_RUN_CLIP
            : ARENA_IDLE_CLIP;

    public (Vector3 Eye, Vector3 Target) Camera => run.Arena != null ? LyricCamera.Arena(run.Feet, Heading) : LyricCamera.Chase(run.Feet, Forward);

    public void Step(ChaseInput chase, ArenaInput arena)
    {
        run.FinishMovie();
        var before = run.Feet;
        var chasing = run.Phase == OpeningPhase.Chase;
        run.Step(chase, arena);
        var moved = run.Feet - before;
        Moving = moved.LengthSquared() > STILL;
        if (chasing && run.Phase == OpeningPhase.Chase && Moving)
            Forward = Vector3.Normalize(moved);
        Ticks++;
    }

    public void Advance(int ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        Enumerable.Range(FIRST, ticks).Aggregate(this, (session, _) =>
        {
            session.Step(default, default);
            return session;
        });
    }
}
