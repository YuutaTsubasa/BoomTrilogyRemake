using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;
using static SDL.SDL_EventType;
using static SDL.SDL_Scancode;

namespace Boom.Display.Checks;

public sealed unsafe partial class BundleMediaChecks
{
    private const string AUTHORED_STAGE = """
        {
          "version": 1,
          "spawn": {"x": 0, "y": 0},
          "view": {"min": {"x": -4, "y": -2}, "max": {"x": 4, "y": 2}},
          "body": {"radius": 0.25, "height": 1, "groundSnap": 0.1, "walkableNormal": 0.5},
          "tuning": {"speed": 6, "acceleration": 60, "gravity": 60, "terminalSpeed": 8, "jumpSpeed": 12},
          "goal": {"stageId": "authored-test", "exit": {"min": {"x": -0.5, "y": 0}, "max": {"x": 0.5, "y": 1}}, "targetRings": 1, "targetTicks": 6},
          "terrain": [{"start": {"x": -4, "y": 0}, "end": {"x": 4, "y": 0}, "normal": {"x": 0, "y": 1}}],
          "pickups": [{"min": {"x": -0.5, "y": 0}, "max": {"x": 0.5, "y": 1}}]
        }
        """;

    [TestMethod]
    [DataRow("\"spawn\": {\"x\": 0, \"y\": 0},")]
    [DataRow("\"exit\": {\"min\": {\"x\": -0.5, \"y\": 0}, \"max\": {\"x\": 0.5, \"y\": 1}}, ")]
    [DataRow(", \"targetTicks\": 6")]
    [DataRow(", \"y\": 0")]
    public void AStageMissingRequiredGeometryOrGoalsIsRejected(string omitted)
    {
        var text = AUTHORED_STAGE.Replace(omitted, string.Empty, StringComparison.Ordinal);
        Assert.AreNotEqual(AUTHORED_STAGE, text);
        using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        Assert.ThrowsExactly<System.Text.Json.JsonException>(() => PlanarStageDefinition.Read(data));
    }

    [TestMethod]
    public void AStageMaySupplyDamageRulesWithoutChangingRequiredGeometry()
    {
        const string PICKUPS = "\"pickups\":";
        const string DAMAGE_AND_PICKUPS = "\"damage\": {\"hazards\": [], \"fallBelow\": -3, \"graceTicks\": 20}, \"pickups\":";
        const int GRACE = 20;
        const float FALL = -3f;
        var text = AUTHORED_STAGE.Replace(PICKUPS, DAMAGE_AND_PICKUPS, StringComparison.Ordinal);
        using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        var stage = PlanarStageDefinition.Read(data);
        Assert.AreEqual(new PlanarDamageRules([], FALL, GRACE), stage.Damage);
    }

    [TestMethod]
    public void AStageCannotRespawnBelowItsOwnFallThreshold()
    {
        const string PICKUPS = "\"pickups\":";
        const string DAMAGE_AND_PICKUPS = "\"damage\": {\"hazards\": [], \"fallBelow\": 1, \"graceTicks\": 20}, \"pickups\":";
        var text = AUTHORED_STAGE.Replace(PICKUPS, DAMAGE_AND_PICKUPS, StringComparison.Ordinal);
        using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        Assert.ThrowsExactly<InvalidDataException>(() => PlanarStageDefinition.Read(data));
    }

    [TestMethod]
    public void ACheckpointCannotRespawnBelowTheFallThreshold()
    {
        const string PICKUPS = "\"pickups\":";
        const string CHECKPOINT_AND_PICKUPS = """
            "damage": {"hazards": [], "fallBelow": -1, "graceTicks": 20},
            "checkpoints": [{"trigger": {"min": {"x": 0, "y": 0}, "max": {"x": 1, "y": 1}}, "spawn": {"x": 0, "y": -2}}],
            "pickups":
            """;
        var text = AUTHORED_STAGE.Replace(PICKUPS, CHECKPOINT_AND_PICKUPS, StringComparison.Ordinal);
        using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        Assert.ThrowsExactly<InvalidDataException>(() => PlanarStageDefinition.Read(data));
    }

    [TestMethod]
    public void RestartingAnAuthoredDefinitionRestoresOnlyItsOwnCheckpoint()
    {
        const string GAME = "crystal", ORIGINAL_EXIT = """"exit": {"min": {"x": -0.5, "y": 0}, "max": {"x": 0.5, "y": 1}}"""";
        const string OTHER_EXIT = """"exit": {"min": {"x": 2, "y": 0}, "max": {"x": 3, "y": 1}}"""";
        const string PICKUPS = "\"pickups\":";
        const string CHECKPOINT_AND_PICKUPS = """
            "checkpoints": [{"trigger": {"min": {"x": 0, "y": 0}, "max": {"x": 1, "y": 1}}, "spawn": {"x": 1, "y": 0}}],
            "pickups":
            """;
        const int FIRST = 0, ONE_RING = 1, NO_CHECKPOINT = -1;
        const long ONE_TICK = 1;
        var text = AUTHORED_STAGE.Replace(ORIGINAL_EXIT, OTHER_EXIT, StringComparison.Ordinal)
            .Replace(PICKUPS, CHECKPOINT_AND_PICKUPS, StringComparison.Ordinal);
        var slot = new SaveSlotFiles(_directory.FullName, GAME, FIRST);
        Read(text).Start(slot).Step(default);

        var resumed = Read(text).Start(slot);
        Assert.AreEqual(FIRST, resumed.ActiveCheckpoint);
        Assert.AreEqual(Vector2.UnitX, resumed.Motion.Feet);
        Assert.AreEqual(ONE_TICK, resumed.Ticks);
        Assert.AreEqual(ONE_RING, resumed.Rings);
        Assert.AreEqual(NO_CHECKPOINT, Read(text + Environment.NewLine).Start(slot).ActiveCheckpoint);

        static PlanarStageDefinition Read(string json)
        {
            using var source = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
            return PlanarStageDefinition.Read(source);
        }
    }

    [TestMethod]
    [DataRow("45", "1", true)]
    [DataRow("2e38", "1", false)]
    [DataRow("45", "1e20", false)]
    public void BundledRingDropsRejectUnsafeRanges(string angle, string reach, bool valid)
    {
        const string PICKUPS = "\"pickups\":", ANGLE = "RING_ANGLE", REACH = "RING_REACH";
        const string DAMAGE = """
            "damage":{"hazards":[],"fallBelow":-10,"graceTicks":2,"ringDrops":{
              "maximum":1,"speedRange":{"x":0,"y":0},"angleDegrees":{"x":0,"y":RING_ANGLE},
              "delayTicks":0,"lifetimeTicks":4,"collectOffset":{"x":0,"y":0},"reach":RING_REACH,"radius":0.1}},
            "pickups":
            """;
        var settings = DAMAGE.Replace(ANGLE, angle, StringComparison.Ordinal).Replace(REACH, reach, StringComparison.Ordinal);
        using var bundle = new LocalBundleReader(_Bundle(AUTHORED_STAGE.Replace(PICKUPS, settings, StringComparison.Ordinal)));
        if (!valid)
        {
            Assert.ThrowsExactly<InvalidDataException>(() => MenuCommands.LoadBundledStage(bundle, STAGE_ID));
            return;
        }

        Assert.IsNotNull(MenuCommands.LoadBundledStage(bundle, STAGE_ID).Damage?.RingDrops);
    }

    [TestMethod]
    public void ADecodedPassageCanFinishAnAuthoredStage()
    {
        const string GAME = "crystal", PICKUPS = "\"pickups\":";
        const string PASSAGES_AND_PICKUPS = """
            "passages": [{"entrance": {"min": {"x": 2, "y": 0}, "max": {"x": 3, "y": 1}}, "destination": {"x": 0, "y": 0}}],
            "pickups":
            """;
        const string ORIGINAL_SPAWN = """"spawn": {"x": 0, "y": 0}"""";
        const string OTHER_SPAWN = """"spawn": {"x": 2, "y": 0}"""";
        const int FIRST = 0, EXPECTED_PERCENT = 2;
        var text = AUTHORED_STAGE.Replace(PICKUPS, PASSAGES_AND_PICKUPS, StringComparison.Ordinal)
            .Replace(ORIGINAL_SPAWN, OTHER_SPAWN, StringComparison.Ordinal);
        using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        var slot = new SaveSlotFiles(_directory.FullName, GAME, FIRST);
        var run = PlanarStageDefinition.Read(data).Start(slot);

        run.Step(default);
        Assert.IsNull(run.Clear);
        run.Step(default(PlanarMotionInput) with { InteractPressed = true });

        Assert.AreEqual(Vector2.Zero, run.Motion.Feet);
        Assert.AreEqual(EXPECTED_PERCENT, SaveCardProgress.Read(slot)?.Percent);
    }

    [TestMethod]
    [DataRow(.5f, 2f, true)]
    [DataRow(0f, 2f, false)]
    [DataRow(1.5f, 2f, false)]
    [DataRow(.5f, 9f, false)]
    public void OnlyValidActorGlideProfilesAreAccepted(float scale, float speed, bool valid)
    {
        const string PICKUPS = "\"pickups\":";
        const string ACTOR_AND_PICKUPS = """
            "actors": [{"name": "Glider", "canHome": false,
              "tuning": {"speed": 6, "acceleration": 60, "gravity": 60, "terminalSpeed": 8, "jumpSpeed": 12},
              "glide": {"gravityScale": SCALE, "fallSpeed": SPEED}}],
            "pickups":
            """;
        const string SCALE = "SCALE", SPEED = "SPEED";
        var template = ACTOR_AND_PICKUPS.Replace(SCALE, scale.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace(SPEED, speed.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        var text = AUTHORED_STAGE.Replace(PICKUPS, template, StringComparison.Ordinal);
        using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));

        if (!valid)
        {
            Assert.ThrowsExactly<InvalidDataException>(() => PlanarStageDefinition.Read(data));
            return;
        }

        Assert.AreEqual(new PlanarGlide(scale, speed), PlanarStageDefinition.Read(data).Actors.Single().Glide);
    }

    [TestMethod]
    public void ADestinationMaySupplyAShieldWithoutIncreasingTheRingCount()
    {
        const string GAME = "crystal", PICKUPS = "\"pickups\":";
        const string EXTRA_AND_PICKUPS = """
            "shields": [{"min": {"x": 0, "y": 0}, "max": {"x": 1, "y": 1}}],
            "pickups":
            """;
        const int FIRST = 0, ONE_RING = 1;
        var text = AUTHORED_STAGE.Replace(PICKUPS, EXTRA_AND_PICKUPS, StringComparison.Ordinal);
        using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        var run = PlanarStageDefinition.Read(data).Start(new SaveSlotFiles(_directory.FullName, GAME, FIRST));

        run.Step(default);

        Assert.IsTrue(run.Shielded);
        Assert.IsTrue(run.CollectedShield(FIRST));
        Assert.AreEqual(ONE_RING, run.Clear?.MostRings);
    }

    [TestMethod]
    [DataRow("Runner", true)]
    [DataRow("runner", false)]
    [DataRow("", false)]
    public void AnAuthoredPassageCanOnlyReferToADeclaredActor(string actor, bool valid)
    {
        const string PICKUPS = "\"pickups\":", REQUIRED = "REQUIRED";
        const string ACTOR_AND_PASSAGES = """
            "actors": [{"name": "Runner", "tuning": {"speed": 6, "acceleration": 60, "gravity": 60, "terminalSpeed": 8, "jumpSpeed": 12}}],
            "passages": [{"entrance": {"min": {"x": 0, "y": 0}, "max": {"x": 1, "y": 1}},
                "destination": {"x": 2, "y": 0}, "requiredActor": "REQUIRED", "useAbility": true}],
            "pickups":
            """;
        var text = AUTHORED_STAGE.Replace(PICKUPS, ACTOR_AND_PASSAGES.Replace(REQUIRED, actor, StringComparison.Ordinal), StringComparison.Ordinal);
        using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        if (!valid)
        {
            Assert.ThrowsExactly<InvalidDataException>(() => PlanarStageDefinition.Read(data));
            return;
        }

        var link = PlanarStageDefinition.Read(data).Passages.Single();
        Assert.AreEqual(actor, link.RequiredActor);
        Assert.IsTrue(link.UseAbility);
    }

    [TestMethod]
    public void ADefinitionWithAUtf8ByteOrderMarkStillLoads()
    {
        var encoding = System.Text.Encoding.UTF8;
        byte[] content = [.. encoding.Preamble, .. encoding.GetBytes(AUTHORED_STAGE)];
        using var source = new MemoryStream(content);
        Assert.AreEqual(Vector2.Zero, PlanarStageDefinition.Read(source).Spawn);
    }

    [TestMethod]
    [DataRow(0f, true)]
    [DataRow(1f, false)]
    public void AnAuthoredSpawnCanJumpImmediatelyOnlyWithGroundSupport(float height, bool supported)
    {
        const string GAME = "crystal";
        const int FIRST = 0;
        using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(AUTHORED_STAGE));
        var stage = PlanarStageDefinition.Read(data);
        var spawn = new Vector2(Vector2.Zero.X, height);
        stage = stage with { Spawn = spawn, Goal = stage.Goal with { Exit = new(Vector2.UnitX, Vector2.One) } };
        var run = stage.Start(new SaveSlotFiles(_directory.FullName, GAME, FIRST));

        run.Step(default(PlanarMotionInput) with { JumpPressed = true });

        Assert.AreEqual(supported, run.Motion.Feet.Y > height);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(" ")]
    public void ABlankStagePathIsReportedAsInvalidInput(string path)
    {
        const string COMMAND = "menu", BUNDLE = "unused.boomassets", STAGE = "--planar-stage";
        Assert.ThrowsExactly<InvalidDataException>(() =>
            MenuCommands.Run([COMMAND, BUNDLE, _directory.FullName, STAGE, path], WIDTH, HEIGHT));
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public void ASelectedCrystalFilePlaysASuppliedDefinitionInTheSharedWindow(bool follow, bool fromBundle)
    {
        const int FIRST = 0, CRYSTAL = 1, SECOND = 1, EXPECTED = 2;
        const string TITLE = "Crystal authored stage", GAME = "crystal";
        const string VIEW = "\"view\":", CAMERA_AND_VIEW = "\"cameraHeight\": 2, \"view\":";
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        var stageJson = follow ? AUTHORED_STAGE.Replace(VIEW, CAMERA_AND_VIEW, StringComparison.Ordinal) : AUTHORED_STAGE;
        using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(stageJson));
        using var bundle = new LocalBundleReader(_Bundle(fromBundle ? stageJson : null));
        var stage = fromBundle ? MenuCommands.LoadBundledStage(bundle, STAGE_ID) : PlanarStageDefinition.Read(data);
        using var window = new PlayWindow(TITLE, WIDTH, HEIGHT);
        var state = new TrilogyMenu(CRYSTAL, [FIRST, SECOND, FIRST], MenuPage.Slots).Apply(MenuInput.Confirm, true);

        Assert.AreEqual(MenuPlayEnd.ReturnToFiles, MenuCommands.PlaySelection(window, bundle, _directory.FullName, state, stage));
        var slot = new SaveSlotFiles(_directory.FullName, GAME, SECOND);
        Assert.AreEqual(EXPECTED, SaveCardProgress.Read(slot)?.Percent);
        Assert.IsFalse(new SaveSlotFiles(_directory.FullName, GAME, FIRST).Occupied);
        Assert.IsFalse(window.Closed);
    }

    [TestMethod]
    public void MenuReturnsToTheSameFileWithTheNewlySavedClear()
    {
        const int FIRST = 0, CRYSTAL = 1, SECOND_SLOT = 1, RING_TARGET = 1, TIME_TARGET = 3, EXPECTED_PERCENT = 2;
        const float ZERO = 0f, FULL = 1f, EDGE = 4f, EXIT_LOW = .2f, EXIT_HIGH = .3f;
        const float SPEED = 30f, ACCELERATION = 1800f, GRAVITY = 60f, TERMINAL = 8f, JUMP = 12f;
        const float RADIUS = .025f, SNAP = .05f, WALKABLE = .5f;
        const int FRAME_MILLISECONDS = 90, FIRST_TICK = 1, FRAME_LIMIT = 3;
        const string GAME = "crystal", STAGE = "test-stage", TITLE = "Crystal menu flow";
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var bundle = new LocalBundleReader(_Bundle());
        using var window = new PlayWindow(TITLE, WIDTH, HEIGHT);
        var slot = new SaveSlotFiles(_directory.FullName, GAME, SECOND_SLOT);
        var returned = false;
        MenuPlayFlow.Run(initial =>
        {
            if (initial is {} resumed)
            {
                returned = true;
                Assert.AreEqual(MenuPage.Slots, resumed.Page);
                Assert.AreEqual(CRYSTAL, resumed.Game);
                Assert.AreEqual(SECOND_SLOT, resumed.Slot);
                Assert.AreEqual(EXPECTED_PERCENT, SaveCardProgress.Read(slot)?.Percent);
                var quit = new SDL_Event { type = (uint)SDL_EVENT_QUIT };
                Assert.IsTrue(SDL_PushEvent(&quit));
                return BundledTrilogyMenu.Run(window, bundle, _directory.FullName, resumed);
            }

            SDL_Scancode[] buttons = [SDL_SCANCODE_RETURN, SDL_SCANCODE_RIGHT, SDL_SCANCODE_RETURN];
            Array.ForEach(buttons, key =>
            {
                var press = new SDL_Event { key = new() { type = SDL_EVENT_KEY_DOWN, windowID = SDL_GetWindowID(window.Handle), scancode = key } };
                Assert.IsTrue(SDL_PushEvent(&press));
            });
            return BundledTrilogyMenu.Run(window, bundle, _directory.FullName, new(CRYSTAL, [FIRST, SECOND_SLOT, FIRST], MenuPage.Slots));
        }, state =>
        {
            Assert.AreEqual(SECOND_SLOT, state.Slot);
            var floor = new PlanarTerrainEdge(new(-EDGE, ZERO), new(EDGE, ZERO), Vector2.UnitY);
            var goal = new AdventureClearGoal(STAGE, new(new(EXIT_LOW, -FULL), new(EXIT_HIGH, FULL)), RING_TARGET, TIME_TARGET);
            var pickup = new PlanarTriggerBounds(new(ZERO, -FULL), new(EXIT_LOW, FULL));
            var run = new CrystalAdventureRun(new(Vector2.Zero, Vector2.Zero, true), new(SPEED, ACCELERATION, GRAVITY, TERMINAL, JUMP),
                new([floor]), new(RADIUS, FULL, SNAP, WALKABLE), slot, goal, [pickup]);
            var frame = FIRST;
            var result = PlanarRunWindow.Play(window, run, current => Assert.IsLessThanOrEqualTo(FIRST_TICK, current.Ticks), Clock);
            Assert.AreEqual(FIRST_TICK, run.Ticks);
            Assert.AreEqual(RING_TARGET, run.Rings);
            Assert.IsNotNull(run.Clear);
            return result;

            TimeSpan Clock()
            {
                Assert.IsLessThan(FRAME_LIMIT, ++frame);
                if (frame != FIRST_TICK)
                    return TimeSpan.FromMilliseconds(FRAME_MILLISECONDS);

                var focus = new SDL_Event { window = new() { type = SDL_EVENT_WINDOW_FOCUS_GAINED, windowID = SDL_GetWindowID(window.Handle) } };
                Assert.IsTrue(SDL_PushEvent(&focus));
                var move = new SDL_Event { key = new() { type = SDL_EVENT_KEY_DOWN, windowID = SDL_GetWindowID(window.Handle), scancode = SDL_SCANCODE_D } };
                Assert.IsTrue(SDL_PushEvent(&move));
                return TimeSpan.Zero;
            }
        });
        Assert.IsTrue(returned);
        Assert.IsTrue(window.Closed);
        Assert.IsFalse(new SaveSlotFiles(_directory.FullName, GAME, FIRST).Occupied);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void MenuHandsOffAnEmptySecondFileWithTheKeyboardOrGamepad(bool controller)
    {
        const int CRYSTAL = 1, SECOND_SLOT = 1;
        const string TITLE = "Shattered Crystal";
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var bundle = new LocalBundleReader(_Bundle());
        using var window = new PlayWindow(TITLE, WIDTH, HEIGHT);
        Assert.IsTrue(SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD));
        try
        {
            using var pad = new LevelGamepadChecks.VirtualPad();
            Push(new() { window = new() { type = SDL_EVENT_WINDOW_FOCUS_GAINED, windowID = SDL_GetWindowID(window.Handle) } });
            if (controller)
            {
                Push(new() { gaxis = new() { type = SDL_EVENT_GAMEPAD_AXIS_MOTION, which = pad.Id,
                    axis = (byte)SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, value = short.MaxValue } });
                Button(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START);
                Button(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START);
                Button(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT);
                Button(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START);
                Button(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT);
                Button(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START);
            }
            else
            {
                SDL_Scancode[] keys = [SDL_SCANCODE_RIGHT, SDL_SCANCODE_RETURN, SDL_SCANCODE_RETURN, SDL_SCANCODE_RIGHT,
                    SDL_SCANCODE_RETURN, SDL_SCANCODE_RIGHT, SDL_SCANCODE_RETURN];
                Array.ForEach(keys, key => Push(new() { key = new() { type = SDL_EVENT_KEY_DOWN, windowID = SDL_GetWindowID(window.Handle), scancode = key } }));
            }

            Push(new() { type = (uint)SDL_EVENT_QUIT });
            var result = BundledTrilogyMenu.Run(window, bundle, _directory.FullName);
            Assert.AreEqual(MenuPage.Play, result.Page);
            Assert.AreEqual(CRYSTAL, result.Game);
            Assert.AreEqual(SECOND_SLOT, result.Slot);

            void Button(SDL_GamepadButton button) => Push(new() { gbutton = new() { type = SDL_EVENT_GAMEPAD_BUTTON_DOWN, which = pad.Id, button = (byte)button } });
        }
        finally { SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD); }

        static void Push(SDL_Event evt) => Assert.IsTrue(SDL_PushEvent(&evt));
    }
}
