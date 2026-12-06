using System.Text.Json.Serialization;
using System.Text.Json;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Replays;

public static class ArenaReplay
{
    [method: JsonConstructor]
    private readonly record struct InputRun(int Ticks, float Forward, float Side, float Turn, bool Jump = false, bool Slam = false, bool Attack = false);
    private const int START = 0;
    private static readonly JsonSerializerOptions JSON = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true
    };

    public static void Run(ChaseStoryState story, ChaseFilmCue ending, ArenaBattlePlan plan, ArenaTerrain terrain, Stream commands, Stream output)
    {
        if (!story.Arrived || story.Movie != null || story.ExitMovie != ending.Movie || ending.Arrival is not {} arrival || story.Rings == null)
            throw new InvalidDataException("Expected an arrived chase save and its matching exit movie.");

        var inputs = JsonSerializer.Deserialize<InputRun[]>(commands, JSON);
        if (inputs == null || inputs.Any(run => run.Ticks <= START || !float.IsFinite(run.Forward)
            || !float.IsFinite(run.Side) || !float.IsFinite(run.Turn)))
            throw new InvalidDataException("Expected positive arena input durations and finite movement axes.");

        var session = new ArenaSession(arrival, story.RingCount, plan);
        var fight = session.Fight;
        string? played = null;
        Array.ForEach(inputs, run =>
        {
            var input = new ArenaInput(run.Forward, run.Side, run.Turn, run.Jump, run.Slam, run.Attack, HoldJump: false, NextHero: false);
            Enumerable.Range(START, run.Ticks).TakeWhile(_ => fight.Music == null).Aggregate(input, (command, _) =>
            {
                if (session.Step(command, terrain).Events.Movie is string movie)
                {
                    played = movie;
                    fight.FinishMovie(movie);
                }

                return command;
            });
        });
        var player = session.Player;
        JsonSerializer.Serialize(output, new
        {
            fight.Tick, Feet = new[] { player.Feet.X, player.Feet.Y, player.Feet.Z }, player.Heading, player.Grounded, player.FallSpeed,
            player.AirJumpUsed, player.Slamming, fight.Rings, fight.Grace, Enemies = fight.Enemies.Count, Movie = played, fight.Music
        }, JSON);
    }
}
