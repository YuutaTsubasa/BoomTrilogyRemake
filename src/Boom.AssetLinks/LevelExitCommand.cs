using System.Globalization;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets;

internal static class LevelExitCommand
{
    public const string EXITS = "read-lyric-exits", ARRIVAL = "read-lyric-arrival", COOK = "cook-lyric-level", LINKED = "cook-lyric-level-link", ROAM = "check-lyric-level", WORLD = "check-lyric-world";
    public static readonly string[] COMMANDS = [EXITS, ARRIVAL, COOK, LINKED, ROAM, WORLD];
    private const int FIRST_FRAME = 0;
    private const string SPACE = " ", NONE = "-", MISSING = "No checkpoint with that save point number.";

    public static int Usage()
    {
        const int FAILURE = 1;
        Console.Error.WriteLine("Level changes: read-lyric-exits <mission.xml> | read-lyric-arrival <mission.xml> <save point>");
        Console.Error.WriteLine("Level stages: cook-lyric-level <level archive> <recipe.json> | check-lyric-level <stage.json> <save point> <frames> | check-lyric-world <stage directory>");
        Console.Error.WriteLine("Linked level stage: cook-lyric-level-link <rol.level.*.asset.json> <disc root | image.wux disc.key common.key>");
        return FAILURE;
    }

    public static void Exits(string mission)
    {
        using var input = File.OpenRead(mission);
        Array.ForEach([.. CryLevelExitImporter.Read(input)], exit => Console.WriteLine(string.Join(SPACE, (object[])[exit.Trigger, exit.Level,
            exit.Savepoint, exit.Movie ?? NONE, .. exit.Areas.Select(area => string.Join(SPACE, area.Position, area.Min, area.Max))])));
    }

    public static void Arrival(string mission, string savepoint)
    {
        using var input = File.OpenRead(mission);
        var arrival = CryLevelExitImporter.Arrival(input, int.Parse(savepoint, NumberStyles.Integer, CultureInfo.InvariantCulture))
            ?? throw new InvalidDataException(MISSING);
        Console.WriteLine(string.Join(SPACE, arrival.Savepoint, arrival.Name, arrival.Spawn, arrival.Heading));
    }

    public static void Cook(string archive, string recipe)
    {
        using var input = File.OpenRead(recipe);
        var stage = LevelStageCook.Read(archive, input);
        using var output = Console.OpenStandardOutput();
        stage.Write(output);
    }

    public static void CookLinked(string link, Func<string, ReadOnlyMemory<byte>> read)
    {
        using var input = File.OpenRead(link);
        var stage = LevelStageCook.Read(input, read);
        using var output = Console.OpenStandardOutput();
        stage.Write(output);
    }

    public static void Roam(string stage, string savepoint, string frames)
    {
        using var input = File.OpenRead(stage);
        if (!int.TryParse(savepoint, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || !int.TryParse(frames, NumberStyles.None, CultureInfo.InvariantCulture, out var steps))
            throw new InvalidDataException("The save point and frames must be whole numbers, 0 or more.");

        var roam = new LevelRoam(LevelStage.Read(input), number);

        Enumerable.Range(FIRST_FRAME, steps).Aggregate(roam, (walking, _) =>
        {
            walking.Step(default);
            return walking;
        });
        Console.WriteLine(string.Join(SPACE, (object[])[roam.Stage.Level, roam.Respawn.Name, roam.Respawn.Spawn, roam.Player.Feet, roam.Player.Grounded,
            roam.Stage.Terrain.Faces.Length, roam.Stage.Exits.Length, roam.Stage.Arrivals.Length, roam.Stage.Rings.Items.Length, roam.Rings]));
    }

    public static void World(string directory)
    {
        const string STAGES = "*.json", MISSING_LEVEL = "no stage", MISSING_ARRIVAL = "no save point", NO_GROUND = "no ground", OK = "ok";
        const float BELOW = 20f;
        var stages = Directory.GetFiles(directory, STAGES).Select(path => { using var input = File.OpenRead(path); return LevelStage.Read(input); })
            .ToDictionary(stage => stage.Level, StringComparer.OrdinalIgnoreCase);
        Array.ForEach([.. stages.Values.SelectMany(stage => stage.Exits.Select(exit => (stage, exit)))], item =>
        {
            var (stage, exit) = item;
            var box = exit.Areas.First();
            var ground = stage.Terrain.Height(box.Position, box.Position.Z + box.Min.Z - BELOW, box.Position.Z + box.Max.Z);
            var state = !stages.TryGetValue(exit.Level, out var next)
                ? MISSING_LEVEL
                : !next.Arrivals.Any(arrival => arrival.Savepoint == exit.Savepoint)
                    ? MISSING_ARRIVAL
                    : ground == null
                        ? NO_GROUND
                        : OK;
            Console.WriteLine(string.Join(SPACE, (object[])[stage.Level, exit.Trigger, exit.Level, exit.Savepoint, exit.Movie ?? NONE, ground?.ToString(CultureInfo.InvariantCulture) ?? NONE, state]));
        });
    }
}
