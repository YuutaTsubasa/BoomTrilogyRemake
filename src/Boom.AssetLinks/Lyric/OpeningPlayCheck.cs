using System.Numerics;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

internal static class OpeningPlayCheck
{
    private sealed record Route(string Name, bool Airborne, int Ticks, Vector3 Feet);
    private const string MISSION = "levels/level01_lyricstomb/mission_mission0.xml", SECOND_ROAD = "S01_Road_02", PAD = "brbJumpPadRoad_01";
    private const string MIDDLE = "L01-01b", LAST = "L01-01c", DESIGN = "S01_Design", COLLECTIBLES = "S01_Collectibles", END = "L01-10";
    private const string MUSIC = "Sounds:music_level_01:L01_05_GP_DiscoveredPath";
    private const int START = 0, STEER_TICKS = 12, ROAD_JUMP = 30, CHASE_TICKS = 3636, ENTRY_RINGS = 38, SWING_PERIOD = 12, EXIT_RINGS = 18;
    private const int DOUBLE_JUMP = 8, STOMP = 17, SPAWNS = 7, POSITIVE = 1;
    private const float FULL = 1f, REST = 0f, TURN = .8f, POSITION_TOLERANCE = .005f;
    private static readonly Route[] ROUTES = [new("ground", false, 493, new(757.48083f, 733.21045f, 85.85129f)),
        new("air", true, 469, new(756.82513f, 733.20325f, 85.85149f))];

    public static void Run(string levelArchive, Stream recipe, TextWriter output)
    {
        var source = new ArenaCookSource(levelArchive);
        var mission = source.Required(MISSION).ToArray();
        var terrain = ArenaTerrainCook.Read(source, recipe);
        var opening = Import(CryOpeningImporter.Read);
        var first = Import(stream => CryRoadImporter.Read(stream, opening.Road));
        var second = Import(stream => CryRoadImporter.Read(stream, SECOND_ROAD));
        var pad = Import(stream => CryLaunchPadImporter.Read(stream, PAD));
        var films = new[] { MIDDLE, LAST }.Select(name => Import(stream => CryChaseFilmImporter.Read(stream, name)));
        var rings = Import(stream => CryChaseRingImporter.Read(stream, [DESIGN, COLLECTIBLES]));
        var battle = Import(stream => CryBattleImporter.Read(stream, LAST));
        var story = new ChaseStory(opening, new(opening, first, pad, second), films, rings: rings);
        var arrived = Enumerable.Range(START, CHASE_TICKS).Any(tick =>
        {
            if (story.State.Movie is string movie)
                story.FinishMovie(movie);

            story.Step(new(tick < STEER_TICKS ? FULL : REST, tick == ROAD_JUMP));
            return story.State.Arrived;
        });
        if (!arrived || story.State.Tick != CHASE_TICKS || story.State.Rings.Count != ENTRY_RINGS)
            throw new InvalidDataException($"Chase ended at frame {story.State.Tick} with {story.State.Rings.Count} rings and arrival={arrived}.");

        output.WriteLine($"Chase reached the arena in {story.State.Tick} frames with {story.State.Rings.Count} rings.");
        Array.ForEach(ROUTES, route => _Fight(ArenaSession.FromChase(story, battle), battle.InputLockTicks, terrain, route, output));

        T Import<T>(Func<Stream, T> read)
        {
            using var stream = new MemoryStream(mission, false);
            return read(stream);
        }
    }

    private static void _Fight(ArenaSession session, int lockTicks, ArenaTerrain terrain, Route route, TextWriter output)
    {
        var fight = session.Fight;
        var spawned = new HashSet<ArenaEnemyId>();
        var completed = Enumerable.Range(START, route.Ticks).Any(tick =>
        {
            var input = _Pursue(session, tick);
            if (route.Airborne && tick < lockTicks)
                input = new(FULL, FULL, FULL, true, true, true);
            else if (route.Airborne && tick - lockTicks <= STOMP)
                input = input with { Turn = TURN, Jump = tick - lockTicks is START or DOUBLE_JUMP, Slam = tick - lockTicks == STOMP };
            var result = session.Step(input, terrain);
            spawned.UnionWith(result.Events.Spawned.Select(enemy => enemy.Id));
            return result.Events.Movie != null;
        });
        if (!completed || fight.Movie != END || fight.Tick != route.Ticks || !fight.Enemies.IsEmpty || fight.Rings != EXIT_RINGS
            || spawned.Count != SPAWNS || Vector3.Distance(session.Player.Feet, route.Feet) > POSITION_TOLERANCE)
            throw new InvalidDataException($"{route.Name} ended at {fight.Tick}, feet {session.Player.Feet}, rings {fight.Rings}, spawned {spawned.Count}, remaining {fight.Enemies.Count}, movie {fight.Movie}.");

        fight.FinishMovie(END);
        if (fight.Music != MUSIC)
            throw new InvalidDataException($"Unexpected {route.Name} post-battle music {fight.Music}.");

        output.WriteLine($"{route.Name} cleared {spawned.Count} enemies in {fight.Tick} frames with {fight.Rings} rings, {END}, {fight.Music}.");
    }

    private static ArenaInput _Pursue(ArenaSession session, int tick)
    {
        var player = session.Player;
        var closest = session.Fight.Visible.MinBy(enemy => Vector3.DistanceSquared(enemy.Position, player.Feet));
        var delta = closest == null ? Vector3.Zero : closest.Position - player.Feet;
        var direction = new Vector2(delta.X, delta.Y);
        direction = direction.LengthSquared() > POSITIVE ? Vector2.Normalize(direction) : Vector2.Zero;
        var forward = new Vector2(MathF.Sin(player.Heading), MathF.Cos(player.Heading));
        return new(Vector2.Dot(direction, forward), Vector2.Dot(direction, new(forward.Y, -forward.X)), REST, Attack: tick % SWING_PERIOD == START);
    }
}
