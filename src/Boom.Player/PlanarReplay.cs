using System.Text.Json;
using System.Text.Json.Serialization;
using Boom.Remake.Assets;
using Boom.Remake.Engine;

namespace Boom.Remake.Player;

[method: JsonConstructor]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal readonly record struct PlanarReplayInput(int Ticks, float Horizontal = PlanarReplayInput.NEUTRAL, bool Jump = false,
    bool Attack = false, bool SwitchActor = false, bool Interact = false, bool AbilityHeld = false, float Vertical = PlanarReplayInput.NEUTRAL)
{
    private const int FIRST = 0;
    private const float NEUTRAL = 0f;

    public PlanarMotionInput At(int step) => step == FIRST
        ? new(Horizontal, Jump, Attack, SwitchActor, Interact, AbilityHeld, Vertical)
        : new(Horizontal, JumpPressed: false, AbilityHeld: AbilityHeld, Vertical: Vertical);
}

internal readonly record struct PlanarReplayResult(string Stage, bool Cleared, long Ticks, int Rings, int Treasures, string? Actor, int Checkpoint, float X, float Y,
    float? ExitX, float? ExitY);

internal static class PlanarReplay
{
    public const string COMMAND = "verify-planar-run", USAGE = "verify-planar-run <local.boomassets> <stage asset ID> <inputs.json>";
    private const string CRYSTAL = "crystal";
    private const int FIRST = 0, SUCCESS = 0, FAILURE = 1;
    private const long MAX_TICKS = FixedStepClock.STEPS_PER_SECOND * 60L * 60L;
    private const float FULL = 1f;

    public static int Command(string[] args, TextWriter output, TextWriter errors)
    {
        if (args is not [COMMAND, var path, var id, var inputs]
            || string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(inputs))
        {
            errors.WriteLine(USAGE);
            return FAILURE;
        }

        using var bundle = new LocalBundleReader(path);
        using var stream = File.OpenRead(inputs);
        var result = Run(MenuCommands.LoadBundledStage(bundle, id), stream);
        output.WriteLine(JsonSerializer.Serialize(result, PlanarReplayJson.Default.PlanarReplayResult));
        return result.Cleared ? SUCCESS : FAILURE;
    }

    internal static PlanarReplayResult Run(PlanarStageDefinition stage, Stream commands)
    {
        var inputs = JsonSerializer.Deserialize(commands, PlanarReplayJson.Default.PlanarReplayInputArray);
        if (inputs is not { Length: > FIRST } || !inputs.All(_Valid) || inputs.Sum(run => (long)run.Ticks) > MAX_TICKS)
            throw new InvalidDataException("Expected nonempty input runs with positive tick counts, axes between -1 and 1, and at most one hour of simulated inputs.");

        var scratch = Directory.CreateTempSubdirectory();
        var slot = new SaveSlotFiles(scratch.FullName, CRYSTAL, FIRST);
        try
        {
            var run = stage.Start(slot);
            inputs.Any(input => Enumerable.Range(FIRST, input.Ticks).Any(step => _Step(run, input.At(step))));
            var feet = run.Motion.Feet;
            return new(stage.Goal.StageId, run.Clear.HasValue, run.Ticks, run.Rings, run.TreasuresCollected, run.ActorName, run.ActiveCheckpoint, feet.X, feet.Y,
                run.ExitContact?.X, run.ExitContact?.Y);
        }
        finally
        {
            File.Delete(slot.Path);
            scratch.Delete();
        }
    }

    private static bool _Step(CrystalAdventureRun run, PlanarMotionInput input)
    {
        run.Step(input);
        var feet = run.Motion.Feet;
        if (!float.IsFinite(feet.X) || !float.IsFinite(feet.Y))
            throw new InvalidDataException($"The planar route reached an invalid position at tick {run.Ticks}.");

        return run.Clear.HasValue;
    }

    private static bool _Valid(PlanarReplayInput input) => input.Ticks > FIRST && input.Horizontal is >= -FULL and <= FULL && input.Vertical is >= -FULL and <= FULL;
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(PlanarReplayInput[]))]
[JsonSerializable(typeof(PlanarReplayResult))]
internal sealed partial class PlanarReplayJson : JsonSerializerContext;
