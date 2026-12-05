using System.Text.Json;
using Boom.Remake.Engine.Lyric;
using Boom.Remake.Replays;

const string CHASE = "run-chase", STORY = "run-chase-story", RINGS = "--rings", ARENA = "run-arena";
const int SUCCESS = 0, FAILURE = 1;
Type[] expected = [typeof(IOException), typeof(UnauthorizedAccessException), typeof(InvalidDataException), typeof(JsonException),
    typeof(ArgumentException), typeof(OverflowException)];

try
{
    switch (args)
    {
        case [ARENA, var story, var ending, var battle, var terrain, var inputs]:
            using (var commands = File.OpenRead(inputs))
            using (var output = Console.OpenStandardOutput())
                ArenaReplay.Run(Read(story, ChaseStoryState.Read), Read(ending, ChaseFilmCue.Read), Read(battle, ArenaBattlePlan.Read),
                    Read(terrain, ArenaTerrain.Read), commands, output);
            return SUCCESS;
        case [CHASE, var opening, var first, var pad, var second, var inputs]:
            return Run(opening, first, pad, second, inputs, null, null);
        case [CHASE, var opening, var first, var pad, var second, var inputs, var saved]:
            return Run(opening, first, pad, second, inputs, saved, null);
        case [STORY, var opening, var first, var pad, var second, var middle, var ending, var inputs]:
            return Run(opening, first, pad, second, inputs, null, [middle, ending]);
        case [STORY, var opening, var first, var pad, var second, var middle, var ending, var inputs, var saved]:
            return Run(opening, first, pad, second, inputs, saved, [middle, ending]);
        case [STORY, var opening, var first, var pad, var second, var middle, var ending, var inputs, RINGS, var layout]:
            return Run(opening, first, pad, second, inputs, null, [middle, ending], layout);
        case [STORY, var opening, var first, var pad, var second, var middle, var ending, var inputs, var saved, RINGS, var layout]:
            return Run(opening, first, pad, second, inputs, saved, [middle, ending], layout);
        default:
            Console.Error.WriteLine("Usage: Boom.Replay run-chase <opening> <first road> <launch pad> <landing road> <inputs> [saved state]");
            Console.Error.WriteLine("       Boom.Replay run-chase-story <opening> <first road> <launch pad> <landing road> <middle film> <last film> <inputs> [story save] [--rings <layout>]");
            Console.Error.WriteLine("       Boom.Replay run-arena <arrived story save> <last film> <battle> <terrain> <inputs>");
            return FAILURE;
    }
}
catch (Exception ex) when (expected.Any(type => type.IsInstanceOfType(ex)))
{
    Console.Error.WriteLine(ex.Message);
    return FAILURE;
}

static int Run(string opening, string first, string pad, string second, string inputs, string? saved, string[]? films, string? ringFile = null)
{
    var intro = Read(opening, ChaseOpening.Read);
    var course = new OpeningChase(intro, Read(first, RoadDefinition.Read), Read(pad, ChaseLaunchPad.Read), Read(second, RoadDefinition.Read),
        saved != null && films == null ? Read(saved, ChaseSegment.Read) : (ChaseSegment?)null);
    using var commands = File.OpenRead(inputs);
    using var output = Console.OpenStandardOutput();
    if (films == null)
    {
        ChaseReplay.Run(course, commands);
        course.State.Write(output);
        return SUCCESS;
    }

    var story = new ChaseStory(intro, course, films.Select(file => Read(file, ChaseFilmCue.Read)),
        saved == null ? null : Read(saved, ChaseStoryState.Read), ringFile == null ? null : Read(ringFile, ChaseRings.Read));
    ChaseReplay.Run(story, commands);
    story.State.Write(output);
    return SUCCESS;
}

static T Read<T>(string file, Func<Stream, T> read)
{
    using var stream = File.OpenRead(file);
    return read(stream);
}
