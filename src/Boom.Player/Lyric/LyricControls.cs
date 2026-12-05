using Boom.Remake.Display;
using Boom.Remake.Engine.Lyric;
using SDL;
using static SDL.SDL_GamepadAxis;
using static SDL.SDL_GamepadButton;
using static SDL.SDL_Scancode;

namespace Boom.Remake.Player.Lyric;

public sealed class LyricControls(LevelGamepad pad, LevelKeyboard keys)
{
    private const float FULL = 1f, NONE = 0f;

    public bool Leave => keys.Pressed(SDL_SCANCODE_ESCAPE) || pad.Pressed(SDL_GAMEPAD_BUTTON_START);

    public ChaseInput Chase() => new(-_Axis(SDL_GAMEPAD_AXIS_LEFTX, SDL_GAMEPAD_BUTTON_DPAD_LEFT, SDL_GAMEPAD_BUTTON_DPAD_RIGHT, SDL_SCANCODE_A, SDL_SCANCODE_D),
        _Jump);

    public ArenaInput Arena() => new(
        -_Axis(SDL_GAMEPAD_AXIS_LEFTY, SDL_GAMEPAD_BUTTON_DPAD_UP, SDL_GAMEPAD_BUTTON_DPAD_DOWN, SDL_SCANCODE_W, SDL_SCANCODE_S),
        _Axis(SDL_GAMEPAD_AXIS_LEFTX, SDL_GAMEPAD_BUTTON_DPAD_LEFT, SDL_GAMEPAD_BUTTON_DPAD_RIGHT, SDL_SCANCODE_A, SDL_SCANCODE_D),
        Math.Clamp(pad.Axis(SDL_GAMEPAD_AXIS_RIGHTX) + _Keys(SDL_SCANCODE_LEFT, SDL_SCANCODE_RIGHT), -FULL, FULL),
        _Jump,
        keys.Pressed(SDL_SCANCODE_C) || pad.Pressed(SDL_GAMEPAD_BUTTON_EAST),
        keys.Pressed(SDL_SCANCODE_X) || pad.Pressed(SDL_GAMEPAD_BUTTON_WEST))
    {
        HoldJump = keys.Held(SDL_SCANCODE_SPACE) || pad.Held(SDL_GAMEPAD_BUTTON_SOUTH),
        NextHero = keys.Pressed(SDL_SCANCODE_TAB) || pad.Pressed(SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER)
    };

    public void FinishStep()
    {
        pad.FinishStep();
        keys.FinishStep();
    }

    private bool _Jump => keys.Pressed(SDL_SCANCODE_SPACE) || pad.Pressed(SDL_GAMEPAD_BUTTON_SOUTH);

    private float _Axis(SDL_GamepadAxis stick, SDL_GamepadButton negativePad, SDL_GamepadButton positivePad, SDL_Scancode negativeKey, SDL_Scancode positiveKey)
    {
        var buttons = (pad.Held(positivePad) ? FULL : NONE) - (pad.Held(negativePad) ? FULL : NONE);
        return Math.Clamp(pad.Axis(stick) + buttons + _Keys(negativeKey, positiveKey), -FULL, FULL);
    }

    private float _Keys(SDL_Scancode negative, SDL_Scancode positive) => (keys.Held(positive) ? FULL : NONE) - (keys.Held(negative) ? FULL : NONE);
}
