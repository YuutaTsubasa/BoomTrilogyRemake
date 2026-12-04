using System.Text.Json;
using Boom.Remake.Engine.Lyric;
using Boom.Remake.Replays;

const string CHASE = "run-chase";
const int SUCCESS = 0, FAILURE = 1;

try
{
    switch (args)
    {
        case [CHASE, var opening, var first, var pad, var second, var inputs]:
            return Run(opening, first, pad, second, inputs, null);
        case [CHASE, var opening, var first, var pad, var second, var inputs, var saved]:
            return Run(opening, first, pad, second, inputs, saved);
        default:
            Console.Error.WriteLine("Usage: Boom.Replay run-chase <opening> <first road> <launch pad> <landing road> <inputs> [saved state]");
            return FAILURE;
    }
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or ArgumentException or OverflowException)
{
    Console.Error.WriteLine(ex.Message);
    return FAILURE;
}

static int Run(string opening, string first, string pad, string second, string inputs, string? saved)
{
    var course = new OpeningChase(Read(opening, ChaseOpening.Read), Read(first, RoadDefinition.Read),
        Read(pad, ChaseLaunchPad.Read), Read(second, RoadDefinition.Read), saved == null ? (ChaseSegment?)null : Read(saved, ChaseSegment.Read));
    using var commands = File.OpenRead(inputs);
    ChaseReplay.Run(course, commands);
    using var output = Console.OpenStandardOutput();
    course.State.Write(output);
    return SUCCESS;
}

static T Read<T>(string file, Func<Stream, T> read)
{
    using var stream = File.OpenRead(file);
    return read(stream);
}
