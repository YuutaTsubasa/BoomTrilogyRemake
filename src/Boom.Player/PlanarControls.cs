using Boom.Remake.Display;
using Boom.Remake.Engine;
using static SDL.SDL_GamepadAxis;
using static SDL.SDL_GamepadButton;
using static SDL.SDL_Scancode;

namespace Boom.Remake.Player;

internal sealed class PlanarControls(LevelGamepad pad, LevelKeyboard keys)
{
    private const float FULL = 1f, CENTER = 0f;

    public bool Leave => keys.Pressed(SDL_SCANCODE_ESCAPE) || pad.Pressed(SDL_GAMEPAD_BUTTON_START);

    public PlanarMotion Step(PlanarMotion motion, PlanarMotionTuning tuning, PlanarTerrain terrain, PlanarBody body) =>
        motion.Step(TakeStep(), tuning, terrain, body);

    public PlanarMotionInput TakeStep()
    {
        var right = keys.Held(SDL_SCANCODE_D) || pad.Held(SDL_GAMEPAD_BUTTON_DPAD_RIGHT);
        var left = keys.Held(SDL_SCANCODE_A) || pad.Held(SDL_GAMEPAD_BUTTON_DPAD_LEFT);
        var axis = pad.Axis(SDL_GAMEPAD_AXIS_LEFTX) + (right ? FULL : CENTER) - (left ? FULL : CENTER);
        var up = keys.Held(SDL_SCANCODE_W) || pad.Held(SDL_GAMEPAD_BUTTON_DPAD_UP);
        var down = keys.Held(SDL_SCANCODE_S) || pad.Held(SDL_GAMEPAD_BUTTON_DPAD_DOWN);
        var vertical = -pad.Axis(SDL_GAMEPAD_AXIS_LEFTY) + (up ? FULL : CENTER) - (down ? FULL : CENTER);
        var jump = keys.Pressed(SDL_SCANCODE_SPACE) || pad.Pressed(SDL_GAMEPAD_BUTTON_SOUTH);
        var attack = keys.Pressed(SDL_SCANCODE_X) || pad.Pressed(SDL_GAMEPAD_BUTTON_WEST);
        var swap = keys.Pressed(SDL_SCANCODE_TAB) || pad.Pressed(SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER);
        var interact = keys.Pressed(SDL_SCANCODE_E) || pad.Pressed(SDL_GAMEPAD_BUTTON_NORTH);
        var ability = keys.Held(SDL_SCANCODE_X) || pad.Held(SDL_GAMEPAD_BUTTON_WEST);
        keys.FinishStep();
        pad.FinishStep();
        return new(axis, jump, attack, swap, interact, ability, vertical);
    }
}
