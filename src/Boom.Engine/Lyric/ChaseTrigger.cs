using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public class ChaseTrigger
{
    private const float REST = 0, AFFINE_W = 1;
    private readonly Matrix4x4 _inverse;
    public Vector3 Position { get; }
    public Vector3 AxisX { get; }
    public Vector3 AxisY { get; }
    public Vector3 AxisZ { get; }
    public Vector3 Min { get; }
    public Vector3 Max { get; }

    public ChaseTrigger(Vector3 position, Vector3 axisX, Vector3 axisY, Vector3 axisZ, Vector3 min, Vector3 max)
    {
        var axes = new Matrix4x4(axisX.X, axisX.Y, axisX.Z, REST, axisY.X, axisY.Y, axisY.Z, REST,
            axisZ.X, axisZ.Y, axisZ.Z, REST, REST, REST, REST, AFFINE_W);
        if (!Matrix4x4.Invert(axes, out _inverse) || !Finite(position) || !Finite(axisX) || !Finite(axisY) || !Finite(axisZ)
            || !Finite(min) || !Finite(max) || Vector3.Min(min, max) != min)
            throw new InvalidDataException("Invalid chase trigger bounds or transform.");

        Position = position;
        AxisX = axisX;
        AxisY = axisY;
        AxisZ = axisZ;
        Min = min;
        Max = max;
    }

    public bool Contains(Vector3 feet)
    {
        var local = Vector3.TransformNormal(feet - Position, _inverse);
        return local == Vector3.Clamp(local, Min, Max);
    }

    protected static bool Finite(Vector3 point) => float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z);
}
