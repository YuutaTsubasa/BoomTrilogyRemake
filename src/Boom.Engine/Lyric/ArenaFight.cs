using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct ArenaFightFrame(ArenaBattleEvents Events, bool Respawn);

public sealed class ArenaFight
{
    private const int HIT_DAMAGE = 1, STOMP_DAMAGE = 2, NO_DAMAGE = 0, HIT_GRACE = 75, RINGS_PER_HIT = 10, ONE_TICK = 1;
    private const int READY = 0, EMPTY = 0;
    private const float STRIKE_REACH = 3.4f, STOMP_REACH = 4.6f;
    private readonly ArenaBattle _battle;
    public ImmutableDictionary<ArenaEnemyId, ArenaSwordsman> Enemies { get; private set; } = ImmutableDictionary<ArenaEnemyId, ArenaSwordsman>.Empty;
    public int Rings { get; private set; }
    public int Grace { get; private set; }
    public string? Movie => _battle.Movie;
    public string? Music => _battle.Music;
    public int Tick => _battle.Tick;
    public IEnumerable<ArenaSwordsman> Visible => _Active().Where(enemy => enemy.Delay == READY);

    public ArenaFight(ArenaBattlePlan plan, int rings)
    {
        if (rings < EMPTY || plan.Opening.Enemies.Concat(plan.Reinforcements.Enemies).Any(spawn => spawn.Kind != ArenaSwordsman.KIND))
            throw new InvalidDataException("Expected nonnegative rings and an arena of swordsmen.");

        _battle = new(plan);
        Rings = rings;
    }

    public ArenaFightFrame Step(Vector3 feet, bool attack, bool stompLanded, IArenaTerrain terrain)
    {
        if (Movie != null || Music != null)
            return new(new([]), false);

        var reach = stompLanded ? STOMP_REACH : STRIKE_REACH;
        var active = _Active().ToArray();
        var target = active.Where(enemy => enemy.Delay == READY && Vector3.DistanceSquared(feet, enemy.Position) < reach * reach)
            .OrderBy(enemy => Vector3.DistanceSquared(feet, enemy.Position)).Select(enemy => (ArenaSwordsman?)enemy).FirstOrDefault();
        var updated = Enemies.ToBuilder();
        var defeats = ImmutableArray.CreateBuilder<ArenaEnemyId>();
        var hit = false;
        Array.ForEach(active, enemy =>
        {
            var (next, contact) = enemy.Advance(feet, _Damage(enemy, feet, reach, attack && enemy == target, stompLanded), terrain);
            hit = hit || contact;
            if (next == null)
            {
                updated.Remove(enemy.Spawn.Id);
                defeats.Add(enemy.Spawn.Id);
            }
            else
                updated[enemy.Spawn.Id] = next.Value;
        });

        var events = _battle.Step(defeats);
        Array.ForEach(events.Spawned.ToArray(), spawn => updated.Add(spawn.Id, ArenaSwordsman.Create(spawn)));
        Enemies = updated.ToImmutable();
        Grace = Math.Max(READY, Grace - ONE_TICK);
        return new(events, _Hurt(hit));
    }

    private static int _Damage(ArenaSwordsman enemy, Vector3 feet, float reach, bool struck, bool stompLanded) =>
        stompLanded && Vector3.DistanceSquared(feet, enemy.Position) < reach * reach
            ? STOMP_DAMAGE
            : struck
                ? HIT_DAMAGE
                : NO_DAMAGE;

    private bool _Hurt(bool hit)
    {
        var respawn = hit && Grace == READY && Rings == EMPTY;
        if (hit && Grace == READY)
        {
            Rings -= Math.Min(RINGS_PER_HIT, Rings);
            Grace = HIT_GRACE;
        }

        return respawn;
    }

    public void FinishMovie(string movie) => _battle.FinishMovie(movie);

    private IEnumerable<ArenaSwordsman> _Active() => Enemies.Values.GroupBy(enemy => enemy.Spawn.Id.Controller)
        .SelectMany(group =>
        {
            var wave = group.Min(enemy => enemy.Spawn.Wave);
            return group.Where(enemy => enemy.Spawn.Wave == wave);
        }).OrderBy(enemy => enemy.Spawn.Id.Point).ThenBy(enemy => enemy.Spawn.Id.Index).ThenBy(enemy => enemy.Spawn.Id.Controller);
}
