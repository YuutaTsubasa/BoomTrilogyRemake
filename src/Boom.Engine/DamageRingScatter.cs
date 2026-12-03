using System.Numerics;

namespace Boom.Remake.Engine;

public sealed class DamageRingScatter
{
    private const int FIRST = 0, ONE = 1, PAIR = 2;
    private const float MIN_SPEED = 0f, DEGREES = 180f;
    private readonly int _maximum;
    private readonly Vector2 _speed, _angleDegrees;

    public DamageRingScatter(int maximum, Vector2 speedRange, Vector2 angleDegrees)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximum);
        if (!float.IsFinite(speedRange.X) || !float.IsFinite(speedRange.Y) || speedRange.X < MIN_SPEED || speedRange.Y < speedRange.X)
            throw new ArgumentOutOfRangeException(nameof(speedRange));

        if (!float.IsFinite(angleDegrees.X) || !float.IsFinite(angleDegrees.Y) || angleDegrees.Y < angleDegrees.X)
            throw new ArgumentOutOfRangeException(nameof(angleDegrees));

        (_maximum, _speed, _angleDegrees) = (maximum, speedRange, angleDegrees);
    }

    public IEnumerable<Vector2> Launch(int lost, int facing)
    {
        var count = Math.Clamp(lost, FIRST, _maximum);
        var pairs = count / PAIR + count % PAIR;
        return Enumerable.Range(FIRST, count).Select(i =>
        {
            var fraction = (float)(i / PAIR + ONE) / pairs;
            var angle = float.Lerp(_angleDegrees.X, _angleDegrees.Y, fraction) * MathF.PI / DEGREES;
            var speed = float.Lerp(_speed.X, _speed.Y, fraction);
            var direction = i % PAIR == FIRST ? facing : -facing;
            return new Vector2(direction * MathF.Sin(angle) * speed, MathF.Cos(angle) * speed);
        });
    }
}
