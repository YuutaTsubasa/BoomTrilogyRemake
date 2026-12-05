using Boom.Remake.Assets.Lyric;

namespace Boom.Remake.Assets;

internal static class LevelListing
{
    private const string SPACE = " ", BOX = "box", SPHERE = "sphere", JUMP = "jump";
    private const int FIRST = 0, LAST = 1;

    public static void Checkpoints(string mission)
    {
        using var input = File.OpenRead(mission);
        Array.ForEach([.. CryCheckpointImporter.Read(input)], checkpoint => Console.WriteLine(string.Join(SPACE, (object[])[checkpoint.Number,
            checkpoint.Name, checkpoint.Spawn, checkpoint.Heading, .. checkpoint.Volumes.Select(volume => volume.Box is {} box
                ? string.Join(SPACE, BOX, box.Position, box.Min, box.Max) : string.Join(SPACE, SPHERE, volume.Center, volume.Radius))])));
    }

    public static void Crowns(string mission)
    {
        using var input = File.OpenRead(mission);
        Array.ForEach([.. CryCrownImporter.Read(input)], crown => Console.WriteLine(string.Join(SPACE, crown.Stat, crown.Position)));
    }

    public static void Tubes(string mission)
    {
        using var input = File.OpenRead(mission);
        Array.ForEach([.. CryTubeRideImporter.Read(input)], tube => Console.WriteLine(string.Join(SPACE, (object[])[tube.Name, tube.Speed,
            tube.Path.Length, tube.Length, tube.Path[FIRST], tube.Path[^LAST], .. tube.JumpToEnter ? [JUMP] : Array.Empty<string>(),
            .. tube.Entries.Select(entry => entry.Box is {} box ? string.Join(SPACE, BOX, box.Position, box.Min, box.Max)
                : string.Join(SPACE, SPHERE, entry.Center, entry.Radius))])));
    }
}
