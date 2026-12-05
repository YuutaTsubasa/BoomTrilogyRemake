namespace Boom.Remake.Engine.Touch;

public readonly record struct TouchPoint(float X, float Y);

public readonly record struct TouchRect(float Left, float Top, float Width, float Height)
{
    private const float ZERO = 0f;

    public bool Contains(TouchPoint point) => Width > ZERO && Height > ZERO
        && point.X >= Left && point.X <= Left + Width && point.Y >= Top && point.Y <= Top + Height;
}

public readonly record struct TouchCircle(TouchPoint Center, float Radius)
{
    public const float SQUARE = 1f;
    private const float ZERO = 0f;

    public bool Contains(TouchPoint point, float aspectRatio = SQUARE)
    {
        if (!float.IsFinite(aspectRatio) || aspectRatio <= ZERO)
            throw new ArgumentOutOfRangeException(nameof(aspectRatio), "Aspect ratio must be a positive finite number.");

        if (Radius <= ZERO)
            return false;

        var dx = (point.X - Center.X) * aspectRatio;
        var dy = point.Y - Center.Y;
        return dx * dx + dy * dy <= Radius * Radius;
    }
}

public readonly record struct TouchZone<T>(T Action, TouchRect Bounds);
