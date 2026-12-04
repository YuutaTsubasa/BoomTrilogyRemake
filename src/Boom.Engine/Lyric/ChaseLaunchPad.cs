using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Engine.Lyric;

public sealed class ChaseLaunchPad
{
    private const float REST = 0, AFFINE_W = 1;
    private readonly Matrix4x4 _inverse;
    public Vector3 Position { get; }
    public Vector3 AxisX { get; }
    public Vector3 AxisY { get; }
    public Vector3 AxisZ { get; }
    public Vector3 Min { get; }
    public Vector3 Max { get; }
    public Vector3 Target { get; }
    public float Speed { get; }
    public float Duration { get; }

    public ChaseLaunchPad(Vector3 position, Vector3 axisX, Vector3 axisY, Vector3 axisZ, Vector3 min, Vector3 max,
        Vector3 target, float speed, float duration)
    {
        var worldAxes = new Matrix4x4(axisX.X, axisX.Y, axisX.Z, REST, axisY.X, axisY.Y, axisY.Z, REST,
            axisZ.X, axisZ.Y, axisZ.Z, REST, REST, REST, REST, AFFINE_W);
        if (!Matrix4x4.Invert(worldAxes, out _inverse) || !_Finite(position) || !_Finite(axisX) || !_Finite(axisY) || !_Finite(axisZ)
            || !_Finite(min) || !_Finite(max) || Vector3.Min(min, max) != min || !_Finite(target)
            || !float.IsFinite(speed) || speed <= REST || !float.IsFinite(duration) || duration < REST)
            throw new InvalidDataException("Invalid chase launch pad bounds, transform, target or flight speed.");

        Position = position;
        AxisX = axisX;
        AxisY = axisY;
        AxisZ = axisZ;
        Min = min;
        Max = max;
        Target = target;
        Speed = speed;
        Duration = duration;
    }

    public ChaseFlight? Launch(Vector3 feet)
    {
        var local = Vector3.TransformNormal(feet - Position, _inverse);
        return local == Vector3.Clamp(local, Min, Max) ? new(feet, Target, Speed, Duration) : null;
    }

    public static ChaseLaunchPad Read(Stream stream) => JsonSerializer.Deserialize<ChaseLaunchPad>(stream, RoadDefinition.JSON)
        ?? throw new InvalidDataException("Expected a chase launch pad.");

    public void Write(Stream stream) => JsonSerializer.Serialize(stream, this, RoadDefinition.JSON);

    private static bool _Finite(Vector3 point) => float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z);
}
