using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public interface IArenaTerrain
{
    Vector3 Slide(Vector3 start, Vector3 goal);
    float? Height(Vector3 feet, float minimum, float maximum);
    Vector2 ChaseGoal(ArenaEnemyId enemy, Vector2 player);
}

public readonly record struct ArenaSwordsman(ArenaSpawn Spawn, Vector3 Position, float Heading, int Health, int Delay, int Cooldown, float FallSpeed)
{
    internal const string KIND = "BrbCommando|Swordsman";
    private const int FULL_HEALTH = 3, ATTACK_COOLDOWN = 65, HIT_PAUSE = 18, TICK = 1, READY = 0;
    private const float STOP_DISTANCE = 1.7f, SPEED = 3.8f, GRAVITY = ArenaPlayer.GRAVITY, STEP_DOWN = .6f, STEP_UP = 1f, PIT_DEPTH = 18f;
    private const float STEP = 1f / RoadChase.HERTZ, ZERO = 0f;

    internal static ArenaSwordsman Create(ArenaSpawn spawn) =>
        new(spawn, spawn.Position, spawn.Heading, FULL_HEALTH, spawn.DelayTicks, ATTACK_COOLDOWN, ZERO);

    internal (ArenaSwordsman? Enemy, bool HitPlayer) Advance(Vector3 feet, int damage, IArenaTerrain terrain)
    {
        if (Delay > READY)
            return (this with { Delay = Delay - TICK }, false);

        if (damage >= Health)
            return (null, false);

        var delta = feet - Position;
        var planar = delta with { Z = ZERO };
        var distance = planar.Length();
        var direction = distance > ZERO ? planar / distance : Vector3.UnitY;
        var position = Position;
        var cooldown = Math.Max(READY, Cooldown - TICK);
        var hit = false;
        if (damage > READY)
        {
            position = terrain.Slide(position, position - direction);
            cooldown = Math.Max(cooldown, HIT_PAUSE);
        }
        else if (distance > STOP_DISTANCE)
        {
            var goal = terrain.ChaseGoal(Spawn.Id, new(feet.X, feet.Y));
            var offset = goal - new Vector2(position.X, position.Y);
            var step = Math.Min(distance - STOP_DISTANCE, SPEED * STEP);
            if (offset.LengthSquared() > step * step)
                offset = Vector2.Normalize(offset) * step;
            position = terrain.Slide(position, position + new Vector3(offset, ZERO));
        }
        else if (cooldown == READY && MathF.Abs(delta.Z) < STOP_DISTANCE)
        {
            cooldown = ATTACK_COOLDOWN;
            hit = true;
        }

        var fall = FallSpeed - GRAVITY * STEP;
        var next = position.Z + fall * STEP;
        if (terrain.Height(position, next - STEP_DOWN, position.Z + STEP_UP) is float height)
        {
            next = height;
            fall = ZERO;
        }

        position.Z = next;
        if (fall < ZERO && next < Spawn.Position.Z - PIT_DEPTH && !terrain.Height(position, float.MinValue, next).HasValue)
            return (null, hit);

        return (this with { Position = position, Heading = MathF.Atan2(direction.X, direction.Y), Health = Health - damage,
            Cooldown = cooldown, FallSpeed = fall }, hit);
    }
}
