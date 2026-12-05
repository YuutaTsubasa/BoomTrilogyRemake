using System.Numerics;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Player.Lyric;

public sealed class LevelSession
{
    private const float STILL = 1e-6f;
    private int _clipStart;
    public WorldTravel Travel { get; }
    public int Ticks { get; private set; }
    public bool Moving { get; private set; }
    public string Clip { get; private set; } = LyricSession.ARENA_IDLE_CLIP;
    public float ClipSeconds => (Ticks - _clipStart) / (float)RoadChase.HERTZ;
    public float Seconds => Ticks / (float)RoadChase.HERTZ;
    public ArenaPlayer Player => Travel.Roam.Player;
    public string Level => Travel.Roam.Stage.Level;
    public (Vector3 Eye, Vector3 Target, float FieldOfView) Camera => LyricCamera.Arena(Player.Feet, Player.Heading);

    public IEnumerable<Vector3> Rings => Travel.Roam.Stage.Rings.Items.Where(ring => !Travel.Roam.Collected.Contains(ring.Name)).Select(ring => ring.Position);

    public LevelSession(Func<string, LevelStage> load, string level, int savepoint) => Travel = new(load, level, savepoint);

    public LevelExit? Step(ArenaInput input)
    {
        if (Travel.Movie is string movie)
            Travel.FinishMovie(movie);

        var before = Player.Feet;
        var exit = Travel.Step(input);
        Moving = exit == null && Vector3.DistanceSquared(before, Player.Feet) > STILL;
        Ticks++;
        var clip = LyricSession.HeroClip(Player, Moving);
        if (clip != Clip)
            _clipStart = Ticks;
        Clip = clip;
        return exit;
    }
}
