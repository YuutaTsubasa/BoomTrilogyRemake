using System.Text.Json.Serialization;
using System.Text.Json;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Replays;

public static class ChaseReplay
{
    [method: JsonConstructor]
    private readonly record struct InputRun(int Ticks, float Side, bool Jump);
    private const int FIRST = 0;
    private static readonly JsonSerializerOptions JSON = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true
    };

    public static void Run(OpeningChase course, Stream commands) => _Run(commands, course.Step);

    public static void Run(ChaseStory story, Stream commands) => _Run(commands, input =>
    {
        if (story.State.Movie is string movie)
            story.FinishMovie(movie);

        story.Step(input);
    });

    private static void _Run(Stream commands, Action<ChaseInput> step)
    {
        var inputs = JsonSerializer.Deserialize<InputRun[]>(commands, JSON);
        if (inputs == null || inputs.Any(run => run.Ticks <= FIRST || !float.IsFinite(run.Side)))
            throw new InvalidDataException("Expected input runs with positive tick counts and finite steering.");

        Array.ForEach(inputs, run =>
        {
            var input = new ChaseInput(run.Side, run.Jump);
            Enumerable.Range(FIRST, run.Ticks).Aggregate(input, (command, _) =>
            {
                step(command);
                return command;
            });
        });
    }
}
