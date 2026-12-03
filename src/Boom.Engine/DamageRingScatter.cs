using System.Numerics;

namespace Boom.Remake.Engine;

public sealed class DamageRingScatter
{
    private const int FIRST = 0, FIRST_PAIR_STEP = 1, PAIR = 2, LEFT = -1, RIGHT = 1;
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
        if (facing is not (LEFT or RIGHT))
            throw new ArgumentOutOfRangeException(nameof(facing));

        var count = Math.Clamp(lost, FIRST, _maximum);
        var pairs = count / PAIR + count % PAIR;
        return Enumerable.Range(FIRST, count).Select(i =>
        {
            var outerEdge = (float)(i / PAIR + FIRST_PAIR_STEP) / pairs;
            var angle = float.Lerp(_angleDegrees.X, _angleDegrees.Y, outerEdge) * MathF.PI / DEGREES;
            var speed = float.Lerp(_speed.X, _speed.Y, outerEdge);
            var direction = i % PAIR == FIRST ? facing : -facing;
            return new Vector2(direction * MathF.Sin(angle) * speed, MathF.Cos(angle) * speed);
        });
    }
}
