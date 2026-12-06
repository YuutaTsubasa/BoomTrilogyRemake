using System.Text.Json;

namespace Boom.Remake.Engine.Lyric;

public sealed class ArenaBattlePlan
{
    private const int ZERO = 0;
    public ArenaSpawnPlan Opening { get; }
    public ArenaSpawnPlan Reinforcements { get; }
    public int MovieDelay { get; }
    public string Movie { get; }
    public string Music { get; }
    public int InputLockTicks { get; }

    public ArenaBattlePlan(ArenaSpawnPlan opening, ArenaSpawnPlan reinforcements, int movieDelay, string movie, string music, int inputLockTicks = ZERO)
    {
        if (opening == null || reinforcements == null || opening.Enemies.Any(enemy => enemy.ActivationTick <= ZERO)
            || reinforcements.Enemies.Any(enemy => enemy.ActivationTick != ZERO)
            || opening.Enemies.Select(enemy => enemy.Id.Controller).Intersect(reinforcements.Enemies.Select(enemy => enemy.Id.Controller)).Any()
            || movieDelay <= ZERO || inputLockTicks < ZERO || string.IsNullOrWhiteSpace(movie) || string.IsNullOrWhiteSpace(music))
            throw new InvalidDataException("Invalid opening battle plan.");

        Opening = opening;
        Reinforcements = reinforcements;
        MovieDelay = movieDelay;
        Movie = movie;
        Music = music;
        InputLockTicks = inputLockTicks;
    }

    public static ArenaBattlePlan Read(Stream input) => JsonSerializer.Deserialize(input, LyricJsonContext.CONFIGURED.ArenaBattlePlan)
        ?? throw new InvalidDataException("Missing opening battle plan.");

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, LyricJsonContext.CONFIGURED.ArenaBattlePlan);
}
