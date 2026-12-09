using Boom.Remake.Display;
using Boom.Remake.Engine;
using static SDL.SDL_GamepadAxis;
using static SDL.SDL_GamepadButton;
using static SDL.SDL_Scancode;

namespace Boom.Remake.Player;

internal sealed class PlanarControls(LevelGamepad pad, LevelKeyboard keys)
{
    private const float FULL = 1f, CENTER = 0f;

    public PlanarMotion Step(PlanarMotion motion, PlanarMotionTuning tuning, PlanarTerrain terrain, PlanarBody body)
    {
        var right = keys.Held(SDL_SCANCODE_D) || pad.Held(SDL_GAMEPAD_BUTTON_DPAD_RIGHT);
        var left = keys.Held(SDL_SCANCODE_A) || pad.Held(SDL_GAMEPAD_BUTTON_DPAD_LEFT);
        var axis = pad.Axis(SDL_GAMEPAD_AXIS_LEFTX) + (right ? FULL : CENTER) - (left ? FULL : CENTER);
        var jump = keys.Pressed(SDL_SCANCODE_SPACE) || pad.Pressed(SDL_GAMEPAD_BUTTON_SOUTH);
        var next = motion.Step(new(axis, jump), tuning, terrain, body);
        keys.FinishStep();
        pad.FinishStep();
        return next;
    }
}
