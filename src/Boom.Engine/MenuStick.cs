namespace Boom.Remake.Engine;

public enum MenuDirection { Left, Right, Up, Down }

public sealed class MenuStick
{
    private const int CENTER = 0, PRESS = 16000, RELEASE = 10000;
    private const ulong INITIAL_MS = 400, REPEAT_MS = 150;
    private short _x, _y;
    private ulong? _repeatAt;
    public MenuDirection? Direction { get; private set; }

    public MenuInput? Move(short x, ulong now)
    {
        _x = x;
        return _Update(now);
    }

    public MenuInput? MoveVertical(short y, ulong now)
    {
        _y = y;
        return _Update(now);
    }

    private MenuInput? _Update(ulong now)
    {
        var held = Direction switch
        {
            MenuDirection.Left => -_x, MenuDirection.Right => _x,
            MenuDirection.Up => -_y, MenuDirection.Down => _y, _ => CENTER
        };
        if (held > RELEASE)
            return null;

        var horizontal = Math.Abs((int)_x);
        var vertical = Math.Abs((int)_y);
        if (Math.Max(horizontal, vertical) < PRESS)
        {
            Direction = null;
            Suspend();
            return null;
        }

        if (horizontal >= vertical)
            Direction = _x < CENTER ? MenuDirection.Left : MenuDirection.Right;
        else
            Direction = _y < CENTER ? MenuDirection.Up : MenuDirection.Down;
        _repeatAt = now + INITIAL_MS;
        return _Action();
    }

    public MenuInput? Repeat(ulong now)
    {
        if (_repeatAt is not {} due || now < due)
            return null;

        _repeatAt = now + REPEAT_MS;
        return _Action();
    }

    public void Suspend() => _repeatAt = null;

    public void Reset()
    {
        _x = CENTER;
        _y = CENTER;
        Direction = null;
        Suspend();
    }

    private MenuInput? _Action() => Direction switch
    {
        MenuDirection.Left or MenuDirection.Up => MenuInput.Previous,
        MenuDirection.Right or MenuDirection.Down => MenuInput.Next,
        _ => null
    };
}
