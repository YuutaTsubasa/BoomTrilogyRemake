namespace Boom.Remake.Engine;

public sealed class MenuStick
{
    private const int CENTER = 0, PRESS = 16000, RELEASE = 10000;
    private const ulong INITIAL_MS = 400, REPEAT_MS = 150;
    private MenuInput? _direction;
    private ulong? _repeatAt;

    public MenuInput? Move(short x, ulong now)
    {
        var distance = Math.Abs((int)x);
        var direction = x < CENTER ? MenuInput.Previous : MenuInput.Next;
        if (distance <= RELEASE || distance < PRESS && direction != _direction)
        {
            _direction = null;
            Suspend();
            return null;
        }

        if (distance < PRESS || direction == _direction)
            return null;

        _direction = direction;
        _repeatAt = now + INITIAL_MS;
        return direction;
    }

    public MenuInput? Repeat(ulong now)
    {
        if (_repeatAt is not {} due || now < due)
            return null;

        _repeatAt = now + REPEAT_MS;
        return _direction;
    }

    public void Suspend() => _repeatAt = null;
}
