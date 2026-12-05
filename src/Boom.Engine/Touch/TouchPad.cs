using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Engine.Touch;

public enum TouchButton { South, West, East, North, LeftShoulder, RightShoulder, Pause }

public readonly record struct TouchStickLayout(TouchRect CaptureArea, float Radius, float DeadZone);

public readonly record struct TouchLookLayout(TouchRect CaptureArea, float FullTurnPerSecond);

public readonly record struct TouchButtonZone(TouchButton Button, TouchCircle Area);

public readonly record struct TouchPadLayout(TouchStickLayout Stick, TouchLookLayout Look, TouchButtonZone[] Buttons)
{
    private const float ORIGIN = 0f, HALF_WIDTH = 0.5f, FULL_HEIGHT = 1f;
    private const float STICK_RADIUS = 0.14f, STICK_DEAD_ZONE = 0.02f, LOOK_FULL_TURN_PER_SECOND = 1.2f;
    private const float FACE_RADIUS = 0.065f, UTILITY_RADIUS = 0.055f;
    private const float SOUTH_X = 0.84f, SOUTH_Y = 0.80f;
    private const float WEST_X = 0.76f, WEST_Y = 0.67f;
    private const float EAST_X = 0.92f, EAST_Y = 0.67f;
    private const float NORTH_X = 0.84f, NORTH_Y = 0.54f;
    private const float LEFT_SHOULDER_X = 0.10f, RIGHT_SHOULDER_X = 0.90f, SHOULDER_Y = 0.12f;
    private const float PAUSE_X = 0.50f, PAUSE_Y = 0.10f;

    public static TouchPadLayout Landscape => new(
        new(new(ORIGIN, ORIGIN, HALF_WIDTH, FULL_HEIGHT), STICK_RADIUS, STICK_DEAD_ZONE),
        new(new(HALF_WIDTH, ORIGIN, HALF_WIDTH, FULL_HEIGHT), LOOK_FULL_TURN_PER_SECOND),
        [
            new(TouchButton.South, new(new(SOUTH_X, SOUTH_Y), FACE_RADIUS)),
            new(TouchButton.West, new(new(WEST_X, WEST_Y), FACE_RADIUS)),
            new(TouchButton.East, new(new(EAST_X, EAST_Y), FACE_RADIUS)),
            new(TouchButton.North, new(new(NORTH_X, NORTH_Y), FACE_RADIUS)),
            new(TouchButton.LeftShoulder, new(new(LEFT_SHOULDER_X, SHOULDER_Y), UTILITY_RADIUS)),
            new(TouchButton.RightShoulder, new(new(RIGHT_SHOULDER_X, SHOULDER_Y), UTILITY_RADIUS)),
            new(TouchButton.Pause, new(new(PAUSE_X, PAUSE_Y), UTILITY_RADIUS))
        ]);
}

public sealed class TouchPad
{
    public const float DEFAULT_STEP = 1f / RoadChase.HERTZ;
    private const float CENTER = 0f, FULL = 1f;
    private readonly TouchStickLayout _stick;
    private readonly TouchLookLayout _look;
    private readonly TouchButtonZone[] _buttons;
    private readonly Dictionary<long, TouchButton> _buttonFingers = [];
    private readonly HashSet<TouchButton> _pressed = [];
    private float _aspectRatio;
    private float _turnDelta;
    private long? _stickFinger;
    private long? _lookFinger;
    private TouchPoint _stickOrigin;
    private TouchPoint _lookLast;

    public float AspectRatio => _aspectRatio;
    public float StickX { get; private set; }
    public float StickY { get; private set; }
    public bool StickActive => _stickFinger.HasValue;
    public bool LookActive => _lookFinger.HasValue;
    public TouchPoint StickOrigin => _stickOrigin;
    public bool Leave => Pressed(TouchButton.Pause);

    public TouchPad(TouchPadLayout layout, float aspectRatio = TouchCircle.SQUARE)
    {
        ArgumentNullException.ThrowIfNull(layout.Buttons);
        if (!float.IsFinite(layout.Stick.Radius) || layout.Stick.Radius <= CENTER)
            throw new ArgumentOutOfRangeException(nameof(layout), "Stick radius must be positive.");

        if (!float.IsFinite(layout.Stick.DeadZone) || layout.Stick.DeadZone < CENTER || layout.Stick.DeadZone >= layout.Stick.Radius)
            throw new ArgumentOutOfRangeException(nameof(layout), "Stick dead zone must be non-negative and smaller than radius.");

        if (!float.IsFinite(layout.Look.FullTurnPerSecond) || layout.Look.FullTurnPerSecond <= CENTER)
            throw new ArgumentOutOfRangeException(nameof(layout), "Look full-turn rate must be positive.");

        SetAspectRatio(aspectRatio);
        _stick = layout.Stick;
        _look = layout.Look;
        _buttons = layout.Buttons.ToArray();
    }

    public void SetAspectRatio(float aspectRatio)
    {
        if (!float.IsFinite(aspectRatio) || aspectRatio <= CENTER)
            throw new ArgumentOutOfRangeException(nameof(aspectRatio), "Aspect ratio must be a positive finite number.");

        _aspectRatio = aspectRatio;
    }

    public void Down(long fingerId, TouchPoint point)
    {
        Up(fingerId);
        if (_TryHitButton(point, out var button))
        {
            _buttonFingers[fingerId] = button;
            _pressed.Add(button);
            return;
        }

        if (!_stickFinger.HasValue && _stick.CaptureArea.Contains(point))
        {
            _stickFinger = fingerId;
            _stickOrigin = point;
            StickX = CENTER;
            StickY = CENTER;
            return;
        }

        if (_lookFinger.HasValue || !_look.CaptureArea.Contains(point))
            return;

        _lookFinger = fingerId;
        _lookLast = point;
    }

    public void Move(long fingerId, TouchPoint point)
    {
        if (_stickFinger == fingerId)
        {
            _MoveStick(point);
            return;
        }

        if (_lookFinger != fingerId)
            return;

        _turnDelta += (point.X - _lookLast.X) * _aspectRatio;
        _lookLast = point;
    }

    public void Up(long fingerId)
    {
        if (_stickFinger == fingerId)
        {
            _stickFinger = null;
            StickX = CENTER;
            StickY = CENTER;
        }

        if (_lookFinger == fingerId)
            _lookFinger = null;

        _buttonFingers.Remove(fingerId);
    }

    public void Cancel(long fingerId)
    {
        if (_lookFinger == fingerId)
            _turnDelta = CENTER;

        Up(fingerId);
    }

    public bool Held(TouchButton button) => _buttonFingers.ContainsValue(button);

    public bool Pressed(TouchButton button) => _pressed.Contains(button);

    public void FinishStep()
    {
        _pressed.Clear();
        _turnDelta = CENTER;
    }

    public void Reset()
    {
        _stickFinger = null;
        _lookFinger = null;
        StickX = CENTER;
        StickY = CENTER;
        _turnDelta = CENTER;
        _buttonFingers.Clear();
        _pressed.Clear();
    }

    public float Turn(float stepSeconds = DEFAULT_STEP)
    {
        if (!float.IsFinite(stepSeconds) || stepSeconds <= CENTER)
            throw new ArgumentOutOfRangeException(nameof(stepSeconds), "Step duration must be a positive finite number.");

        return Math.Clamp(_turnDelta / (_look.FullTurnPerSecond * stepSeconds), -FULL, FULL);
    }

    public ChaseInput Chase() => new(-StickX, Pressed(TouchButton.South));

    public ArenaInput Arena(float stepSeconds = DEFAULT_STEP) => new(
        -StickY,
        StickX,
        Turn(stepSeconds),
        Pressed(TouchButton.South),
        Pressed(TouchButton.East),
        Pressed(TouchButton.West))
    {
        HoldJump = Held(TouchButton.South),
        NextHero = Pressed(TouchButton.RightShoulder)
    };

    private void _MoveStick(TouchPoint point)
    {
        var dx = (point.X - _stickOrigin.X) * _aspectRatio;
        var dy = point.Y - _stickOrigin.Y;
        var distance = MathF.Sqrt(dx * dx + dy * dy);
        if (distance <= _stick.DeadZone)
        {
            StickX = CENTER;
            StickY = CENTER;
            return;
        }

        var span = _stick.Radius - _stick.DeadZone;
        var magnitude = Math.Min(FULL, (distance - _stick.DeadZone) / span);
        StickX = dx / distance * magnitude;
        StickY = dy / distance * magnitude;
    }

    private bool _TryHitButton(TouchPoint point, out TouchButton button)
    {
        var hit = _buttons.FirstOrDefault(zone => zone.Area.Contains(point, _aspectRatio));
        if (!hit.Area.Contains(point, _aspectRatio))
        {
            button = default;
            return false;
        }

        button = hit.Button;
        return true;
    }
}
