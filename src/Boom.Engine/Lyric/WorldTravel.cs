using System.Collections.Immutable;

namespace Boom.Remake.Engine.Lyric;

public sealed class WorldTravel
{
    private readonly Func<string, LevelStage> _load;
    public LevelRoam Roam { get; private set; }
    public string? Movie { get; private set; }
    public ImmutableArray<LevelExit> Trail { get; private set; } = [];

    public WorldTravel(Func<string, LevelStage> load, string level, int savepoint)
    {
        _load = load;
        Roam = new(_Load(level), savepoint);
    }

    public LevelExit? Step(ArenaInput input)
    {
        if (Movie != null || Roam.Step(input) is not {} exit)
            return null;

        Trail = Trail.Add(exit);
        Movie = exit.Movie;
        Roam = new(_Load(exit.Level), exit.Savepoint);
        return exit;
    }

    public bool FinishMovie(string movie)
    {
        if (!string.Equals(Movie, movie, StringComparison.Ordinal))
            return false;

        Movie = null;
        return true;
    }

    private LevelStage _Load(string level)
    {
        var stage = _load(level);
        return string.Equals(stage.Level, level, StringComparison.OrdinalIgnoreCase)
            ? stage : throw new InvalidDataException($"Asked for level {level} but got {stage.Level}.");
    }
}
