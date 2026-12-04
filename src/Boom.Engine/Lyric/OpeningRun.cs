using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public enum OpeningPhase { Chase, Arena, Cleared }

public sealed class OpeningRun(OpeningStage stage, ChaseStoryState? saved = null)
{
    public ChaseStory Chase { get; } = stage.Begin(saved);
    public ArenaSession? Arena { get; private set; }

    public OpeningPhase Phase => Arena switch
    {
        null => OpeningPhase.Chase,
        { Fight: { Movie: null, Music: not null } } => OpeningPhase.Cleared,
        _ => OpeningPhase.Arena
    };

    public string? Movie => Arena != null ? Arena.Fight.Movie : Chase.State.Movie;
    public string? Music => Arena?.Fight.Music ?? Chase.State.Music;
    public Vector3 Feet => Arena?.Player.Feet ?? Chase.Feet;

    public bool FinishMovie()
    {
        if (Movie is not string movie)
            return false;

        if (Arena == null)
            return Chase.FinishMovie(movie);

        Arena.Fight.FinishMovie(movie);
        return true;
    }

    public ArenaFightFrame? Step(ChaseInput chase, ArenaInput arena)
    {
        if (Movie != null || Phase == OpeningPhase.Cleared)
            return null;

        if (Arena != null)
            return Arena.Step(arena, stage.Terrain);

        Chase.Step(chase);
        if (Chase.State.Arrived)
            Arena = stage.EnterArena(Chase);
        return null;
    }
}
