using System.Numerics;
using System.Runtime.InteropServices;

namespace Boom.Remake.Display.Scene;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct SceneDirectionalLight(Vector4 Direction, Vector4 Color)
{
    private const float UNUSED = 0f;
    private const float MIN_STABLE_SQUARED = 1e-30f;

    public SceneDirectionalLight(Vector3 direction, Vector3 color) : this(
        new Vector4(_Normalize(direction), UNUSED), new Vector4(color, UNUSED)) { }

    private static Vector3 _Normalize(Vector3 direction)
    {
        if (direction.LengthSquared() is >= MIN_STABLE_SQUARED and < float.PositiveInfinity)
            return Vector3.Normalize(direction);

        var scale = MathF.Max(MathF.Abs(direction.X), MathF.Max(MathF.Abs(direction.Y), MathF.Abs(direction.Z)));
        if (scale is not (> UNUSED and < float.PositiveInfinity))
            return Vector3.Zero;

        return Vector3.Normalize(direction / scale);
    }
}

[StructLayout(LayoutKind.Sequential)]
public readonly record struct SceneIllumination(Vector4 Ambient, SceneDirectionalLight First, SceneDirectionalLight Second,
    SceneDirectionalLight Third, SceneDirectionalLight Fourth)
{
    public const int DIRECTIONAL_CAPACITY = 4;
    private const int FIRST = 0, SECOND = 1, THIRD = 2, FOURTH = 3;
    private const float UNUSED = 0f;

    public SceneIllumination(Vector3 ambient, IReadOnlyList<SceneDirectionalLight> directions)
        : this(new(ambient, UNUSED), directions.ElementAtOrDefault(FIRST), directions.ElementAtOrDefault(SECOND),
            directions.ElementAtOrDefault(THIRD), directions.ElementAtOrDefault(FOURTH))
    {
        if (directions.Count > DIRECTIONAL_CAPACITY)
            throw new InvalidDataException($"A scene light group can use up to {DIRECTIONAL_CAPACITY} directional lights.");
    }
}
