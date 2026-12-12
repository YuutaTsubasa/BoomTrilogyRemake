using System.Text;
using System.Text.Json;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

public sealed partial class BundleMediaChecks
{
    [TestMethod]
    public void RejectsAStageWithMissingDepthsForPlacedRings()
    {
        const string PICKUPS = "\"pickups\"", WITH_DEPTHS = "\"pickupDepths\":[],\"pickups\"";
        using var data = new MemoryStream(Encoding.UTF8.GetBytes(AUTHORED_STAGE.Replace(PICKUPS, WITH_DEPTHS, StringComparison.Ordinal)));
        Assert.ThrowsExactly<InvalidDataException>(() => PlanarStageDefinition.Read(data));
    }

    [TestMethod]
    [DataRow("""[{"ticks":1}]""", false)]
    [DataRow("""[{"ticks":1,"interact":true}]""", true)]
    public void AStageCanRequireInteractionToUseItsExit(string input, bool clear)
    {
        const string GOAL = "\"stageId\"", INTERACTIVE = "\"teleporterDepth\":0,\"stageId\"";
        using var data = new MemoryStream(Encoding.UTF8.GetBytes(AUTHORED_STAGE.Replace(GOAL, INTERACTIVE, StringComparison.Ordinal)));
        using var trace = new MemoryStream(Encoding.UTF8.GetBytes(input));
        var stage = PlanarStageDefinition.Read(data);
        Assert.AreEqual(clear, PlanarReplay.Run(stage, trace).Cleared);
    }

    [TestMethod]
    [DataRow("""[{"ticks":60,"horizontal":1}]""", true, 0)]
    [DataRow("""[{"ticks":1}]""", false, 1)]
    public void PlanarReplayReturnsAResultAndReportsWhetherTheRouteCleared(string trace, bool cleared, int exitCode)
    {
        const string OLD_EXIT = """ "exit": {"min": {"x": -0.5, "y": 0}, "max": {"x": 0.5, "y": 1}} """;
        const string NEW_EXIT = """ "exit": {"min": {"x": 0.75, "y": 0}, "max": {"x": 1, "y": 1}} """;
        const string COMMAND = "verify-planar-run", INPUT = "inputs.json", EXPECTED_STAGE = "authored-test";
        const string STAGE = "stage", CLEARED = "cleared", RINGS = "rings", TICKS = "ticks", EXIT_X = "exitX", EXIT_Y = "exitY";
        const float EXIT = .75f, FLOOR = 0f;
        const int ONE_RING = 1, TRACE_LENGTH = 60;
        var stage = AUTHORED_STAGE.Replace(OLD_EXIT.Trim(), NEW_EXIT.Trim(), StringComparison.Ordinal);
        var local = _Bundle(stage);
        var inputs = Path.Combine(_directory.FullName, INPUT);
        File.WriteAllText(inputs, trace);
        using var output = new StringWriter();

        Assert.AreEqual(exitCode, PlanarReplay.Command([COMMAND, local, STAGE_ID, inputs], output, TextWriter.Null));

        using var result = JsonDocument.Parse(output.ToString());
        var report = result.RootElement;
        Assert.AreEqual(EXPECTED_STAGE, report.GetProperty(STAGE).GetString());
        Assert.AreEqual(cleared, report.GetProperty(CLEARED).GetBoolean());
        Assert.AreEqual(ONE_RING, report.GetProperty(RINGS).GetInt32());
        Assert.IsLessThan(TRACE_LENGTH, report.GetProperty(TICKS).GetInt32());
        Assert.AreEqual(cleared ? EXIT : null, Coordinate(EXIT_X));
        Assert.AreEqual(cleared ? FLOOR : null, Coordinate(EXIT_Y));

        float? Coordinate(string property)
        {
            var value = report.GetProperty(property);
            return value.ValueKind is JsonValueKind.Null ? null : value.GetSingle();
        }
    }

    [TestMethod]
    [DataRow("""[{"ticks":0}]""")]
    [DataRow("""[{"ticks":1,"horizontal":2}]""")]
    [DataRow("""[{"ticks":1,"vertical":-2}]""")]
    [DataRow("""[{"ticks":216001}]""")]
    public void PlanarReplayRejectsInvalidInputRuns(string input)
    {
        using var data = new MemoryStream(Encoding.UTF8.GetBytes(AUTHORED_STAGE));
        using var trace = new MemoryStream(Encoding.UTF8.GetBytes(input));
        var stage = PlanarStageDefinition.Read(data);

        Assert.ThrowsExactly<InvalidDataException>(() => PlanarReplay.Run(stage, trace));
    }

    [TestMethod]
    public void PlanarReplayReportsOverflowAsInvalidStageData()
    {
        const string TRACE = """[{"ticks":120}]""", EXPECTED = "invalid position";
        const float EXTREME = 3e38f, FAR = 4f;
        using var data = new MemoryStream(Encoding.UTF8.GetBytes(AUTHORED_STAGE));
        using var trace = new MemoryStream(Encoding.UTF8.GetBytes(TRACE));
        var stage = PlanarStageDefinition.Read(data);
        var point = new System.Numerics.Vector2(FAR, FAR);
        stage = stage with
        {
            Terrain = [],
            Tuning = stage.Tuning with { Gravity = EXTREME, TerminalSpeed = EXTREME },
            Goal = stage.Goal with { Exit = new(point, point) }
        };

        var error = Assert.ThrowsExactly<InvalidDataException>(() => PlanarReplay.Run(stage, trace));
        StringAssert.Contains(error.Message, EXPECTED);
    }

    [TestMethod]
    public void PlanarReplayOnlyRepeatsHeldInputsWithinARun()
    {
        const int FIRST = 0, NEXT = 1, LENGTH = 2;
        const float AXIS = .5f;
        var input = new PlanarReplayInput(LENGTH, AXIS, Jump: true, Attack: true, SwitchActor: true, Interact: true, AbilityHeld: true, Vertical: -AXIS);

        Assert.AreEqual(new Boom.Remake.Engine.PlanarMotionInput(AXIS, true, true, true, true, true, -AXIS), input.At(FIRST));
        Assert.AreEqual(new Boom.Remake.Engine.PlanarMotionInput(AXIS, false, AbilityHeld: true, Vertical: -AXIS), input.At(NEXT));
    }
}
