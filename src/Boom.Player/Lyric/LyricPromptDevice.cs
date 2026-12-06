using Boom.Remake.Display;
using SDL;

namespace Boom.Remake.Player.Lyric;

public sealed class LyricPromptDevice(bool gamepad)
{
    public bool Gamepad { get; private set; } = gamepad;

    public void Handle(SDL_Event evt, LevelGamepad pad, LevelKeyboard keys)
    {
        if (pad.Used(evt))
            Gamepad = true;
        else if (keys.Used(evt))
            Gamepad = false;
    }
}
