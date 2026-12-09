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
    [TestMethod]
    public void MenuReturnsToTheSameFileWithTheNewlySavedClear()
    {
        const int FIRST = 0, CRYSTAL = 1, SECOND_SLOT = 1, RINGS = 4, TARGET = 3, EXPECTED_PERCENT = 2;
        const float ZERO = 0f, FULL = 1f, EDGE = 4f, EXIT_LOW = .2f, EXIT_HIGH = .3f;
        const float SPEED = 30f, ACCELERATION = 1800f, GRAVITY = 60f, TERMINAL = 8f, JUMP = 12f;
        const float RADIUS = .025f, SNAP = .05f, WALKABLE = .5f;
        const int FRAME_MILLISECONDS = 90, FIRST_TICK = 1, FRAME_LIMIT = 3, ONE_RING_SAMPLE = 1;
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
            var goal = new AdventureClearGoal(STAGE, new(new(EXIT_LOW, -FULL), new(EXIT_HIGH, FULL)), TARGET, TARGET);
            var run = new CrystalAdventureRun(new(Vector2.Zero, Vector2.Zero, true), new(SPEED, ACCELERATION, GRAVITY, TERMINAL, JUMP),
                new([floor]), new(RADIUS, FULL, SNAP, WALKABLE), slot, goal);
            var frame = FIRST;
            var ringSamples = FIRST;
            var result = PlanarRunWindow.Play(window, run, Rings, current => Assert.IsLessThanOrEqualTo(FIRST_TICK, current.Ticks), Clock);
            Assert.AreEqual(FIRST_TICK, run.Ticks);
            Assert.AreEqual(ONE_RING_SAMPLE, ringSamples);
            Assert.IsNotNull(run.Clear);
            return result;

            int Rings()
            {
                ringSamples++;
                return RINGS;
            }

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
