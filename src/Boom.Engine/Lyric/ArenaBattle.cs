using System.Collections.Immutable;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct ArenaBattleEvents(ImmutableArray<ArenaSpawn> Spawned, string? Movie = null);

public sealed class ArenaBattle(ArenaBattlePlan plan)
{
    private const int ARRIVAL_TICK = 0, TICK_STEP = 1;
    private ImmutableHashSet<ArenaEnemyId> _defeated = [];
    private int? _reinforcedAt;
    private int? _clearedAt;

    public int Tick { get; private set; }
    public string? Movie { get; private set; }
    public string? Music { get; private set; }

    public ArenaBattleEvents Step(IEnumerable<ArenaEnemyId> defeated)
    {
        if (Movie != null || Music != null)
            return new([]);

        var previous = Tick;
        var tick = checked(previous + TICK_STEP);
        var phase = _reinforcedAt.HasValue ? plan.Reinforcements : plan.Opening;
        var available = phase.Enemies.Where(spawn => (long)spawn.ActivationTick + (_reinforcedAt ?? ARRIVAL_TICK) + spawn.DelayTicks <= previous)
            .Select(spawn => spawn.Id).ToHashSet();
        var deaths = defeated.ToImmutableHashSet();
        if (!deaths.IsSubsetOf(available) || deaths.Overlaps(_defeated))
            throw new InvalidDataException("Reported defeat of an inactive arena enemy.");

        Tick = tick;
        _defeated = _defeated.Union(deaths);
        var spawned = _reinforcedAt.HasValue ? [] : plan.Opening.Activate(tick).ToImmutableArray();
        if (_clearedAt == null && phase.Enemies.All(spawn => _defeated.Contains(spawn.Id)))
        {
            if (_reinforcedAt == null)
            {
                _reinforcedAt = tick;
                spawned = spawned.AddRange(plan.Reinforcements.Enemies);
            }
            else
                _clearedAt = tick;
        }

        if (_clearedAt is int clear && tick - clear == plan.MovieDelay)
            Movie = plan.Movie;
        return new(spawned, Movie);
    }

    public void FinishMovie(string movie)
    {
        if (Movie == null || movie != Movie)
            throw new InvalidOperationException("No matching arena movie is playing.");

        Movie = null;
        Music = plan.Music;
    }
}
