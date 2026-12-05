using System.Globalization;
using Boom.Remake.Assets.Lyric;

namespace Boom.Remake.Assets;

internal static class LevelExitCommand
{
    public const string EXITS = "read-lyric-exits", ARRIVAL = "read-lyric-arrival";
    private const string SPACE = " ", NONE = "-", MISSING = "No checkpoint with that save point number.";

    public static int Usage()
    {
        const int FAILURE = 1;
        Console.Error.WriteLine("Level changes: read-lyric-exits <mission.xml> | read-lyric-arrival <mission.xml> <save point>");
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
}
