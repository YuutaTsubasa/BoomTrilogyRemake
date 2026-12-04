using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public enum OpeningPhase { Chase, Arena, Cleared }

public sealed class OpeningRun
{
    private readonly OpeningStage _stage;
    public ChaseStory Chase { get; }
    public ArenaSession? Arena { get; private set; }

    public OpeningRun(OpeningStage stage, ChaseStoryState? saved = null)
    {
        _stage = stage;
        Chase = stage.Begin(saved);
        if (Chase.State.Arrived)
            Arena = stage.EnterArena(Chase);
    }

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
            return Arena.Step(arena, _stage.Terrain);

        Chase.Step(chase);
        if (Chase.State.Arrived)
            Arena = _stage.EnterArena(Chase);
        return null;
    }
}
