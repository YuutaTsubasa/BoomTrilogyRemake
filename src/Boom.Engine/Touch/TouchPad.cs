using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Engine.Touch;

public enum TouchButton { South, West, East, North, LeftShoulder, RightShoulder, Pause }

public readonly record struct TouchStickLayout(TouchRect CaptureArea, float Radius, float DeadZone);

public readonly record struct TouchButtonZone(TouchButton Button, TouchCircle Area);

public readonly record struct TouchPadLayout(TouchStickLayout Stick, TouchButtonZone[] Buttons)
{
    private const float ORIGIN = 0f, HALF_WIDTH = 0.5f, FULL_HEIGHT = 1f;
    private const float STICK_RADIUS = 0.14f, STICK_DEAD_ZONE = 0.02f;
    private const float FACE_RADIUS = 0.065f, UTILITY_RADIUS = 0.055f;
    private const float SOUTH_X = 0.84f, SOUTH_Y = 0.80f;
    private const float WEST_X = 0.76f, WEST_Y = 0.67f;
    private const float EAST_X = 0.92f, EAST_Y = 0.67f;
    private const float NORTH_X = 0.84f, NORTH_Y = 0.54f;
    private const float LEFT_SHOULDER_X = 0.10f, RIGHT_SHOULDER_X = 0.90f, SHOULDER_Y = 0.12f;
    private const float PAUSE_X = 0.50f, PAUSE_Y = 0.10f;

    public static TouchPadLayout Landscape => new(
        new(new(ORIGIN, ORIGIN, HALF_WIDTH, FULL_HEIGHT), STICK_RADIUS, STICK_DEAD_ZONE),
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
    private const float CENTER = 0f, FULL = 1f;
    private readonly TouchStickLayout _stick;
    private readonly TouchButtonZone[] _buttons;
    private readonly Dictionary<long, TouchButton> _buttonFingers = [];
    private readonly HashSet<TouchButton> _pressed = [];
    private float _aspectRatio;
    private long? _stickFinger;
    private TouchPoint _stickOrigin;

    public float AspectRatio => _aspectRatio;
    public float StickX { get; private set; }
    public float StickY { get; private set; }
    public bool StickActive => _stickFinger.HasValue;
    public TouchPoint StickOrigin => _stickOrigin;
    public bool Leave => Pressed(TouchButton.Pause);

    public TouchPad(TouchPadLayout layout, float aspectRatio = TouchCircle.SQUARE)
    {
        ArgumentNullException.ThrowIfNull(layout.Buttons);
        if (layout.Stick.Radius <= CENTER)
            throw new ArgumentOutOfRangeException(nameof(layout), "Stick radius must be positive.");

        if (layout.Stick.DeadZone < CENTER || layout.Stick.DeadZone >= layout.Stick.Radius)
            throw new ArgumentOutOfRangeException(nameof(layout), "Stick dead zone must be non-negative and smaller than radius.");

        SetAspectRatio(aspectRatio);
        _stick = layout.Stick;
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

        if (_stickFinger.HasValue || !_stick.CaptureArea.Contains(point))
            return;

        _stickFinger = fingerId;
        _stickOrigin = point;
        StickX = CENTER;
        StickY = CENTER;
    }

    public void Move(long fingerId, TouchPoint point)
    {
        if (_stickFinger != fingerId)
            return;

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

    public void Up(long fingerId)
    {
        if (_stickFinger == fingerId)
        {
            _stickFinger = null;
            StickX = CENTER;
            StickY = CENTER;
        }

        _buttonFingers.Remove(fingerId);
    }

    public void Cancel(long fingerId) => Up(fingerId);

    public bool Held(TouchButton button) => _buttonFingers.ContainsValue(button);

    public bool Pressed(TouchButton button) => _pressed.Contains(button);

    public void FinishStep() => _pressed.Clear();

    public void Reset()
    {
        _stickFinger = null;
        StickX = CENTER;
        StickY = CENTER;
        _buttonFingers.Clear();
        _pressed.Clear();
    }

    public ChaseInput Chase() => new(-StickX, Pressed(TouchButton.South));

    public ArenaInput Arena() => new(
        -StickY,
        StickX,
        CENTER,
        Pressed(TouchButton.South),
        Pressed(TouchButton.East),
        Pressed(TouchButton.West))
    {
        HoldJump = Held(TouchButton.South),
        NextHero = Pressed(TouchButton.RightShoulder)
    };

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
