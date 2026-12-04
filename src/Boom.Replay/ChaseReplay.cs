using System.Text.Json;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Replays;

public static class ChaseReplay
{
    private sealed record InputRun(int Ticks, float Side, bool Jump);
    private const int FIRST = 0;
    private static readonly JsonSerializerOptions JSON = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true
    };

    public static void Run(OpeningChase course, Stream commands)
    {
        var inputs = JsonSerializer.Deserialize<InputRun[]>(commands, JSON);
        if (inputs == null || inputs.Any(run => run == null || run.Ticks <= FIRST || !float.IsFinite(run.Side)))
            throw new InvalidDataException("Expected input runs with positive tick counts and finite steering.");

        Array.ForEach(inputs, run =>
        {
            var input = new ChaseInput(run.Side, run.Jump);
            Enumerable.Range(FIRST, run.Ticks).Aggregate(course, (game, _) =>
            {
                game.Step(input);
                return game;
            });
        });
    }
}
