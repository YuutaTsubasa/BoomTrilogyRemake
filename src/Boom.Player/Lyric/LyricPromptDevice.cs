using SDL;

namespace Boom.Remake.Player.Lyric;

public sealed class LyricPromptDevice(bool gamepad)
{
    private const int DEAD_ZONE = 8000;

    public bool Gamepad { get; private set; } = gamepad;

    public void Handle(SDL_Event evt)
    {
        var type = (SDL_EventType)evt.type;
        if (type == SDL_EventType.SDL_EVENT_KEY_DOWN)
            Gamepad = false;
        else if (type == SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN
            || type == SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION && Math.Abs((int)evt.gaxis.value) > DEAD_ZONE)
            Gamepad = true;
    }
}
