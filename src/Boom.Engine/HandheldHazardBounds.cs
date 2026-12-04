using System.Numerics;

namespace Boom.Remake.Engine;

public sealed class HandheldHazardBounds
{
    private const float HALF_WIDTH = .4f, HALF_HEIGHT = .8f, END_OF_STEP = 1f;
    private static readonly Vector3 CENTER = Vector3.UnitY * HALF_HEIGHT;
    private readonly HandheldObstacleBounds _local;
    private readonly Matrix4x4 _inverse;
    private readonly Vector3 _extent;

    public HandheldHazardBounds(HandheldObstacleBounds localBounds, Matrix4x4 worldToLocal)
    {
        _local = localBounds;
        _inverse = worldToLocal;
        _extent = _Extent(worldToLocal);
    }

    public bool Touches(Vector3 previousFeet, Vector3 nextFeet, Vector3 previousOffset = default, Vector3 nextOffset = default)
    {
        var start = Vector3.Transform(previousFeet + CENTER - previousOffset, _inverse);
        var end = Vector3.Transform(nextFeet + CENTER - nextOffset, _inverse);
        return SegmentBox.Entry(start, end, _local.Min - _extent, _local.Max + _extent) <= END_OF_STEP;
    }

    public bool Touches(Vector3 previousFeet, Vector3 nextFeet, Matrix4x4 previousMotion, Matrix4x4 nextMotion)
    {
        if (!Matrix4x4.Invert(previousMotion, out var start) || !Matrix4x4.Invert(nextMotion, out var end))
            throw new InvalidDataException("A moving handheld hazard has a singular transform.");

        start *= _inverse;
        end *= _inverse;
        var extent = Vector3.Max(_Extent(start), _Extent(end));
        return SegmentBox.Entry(Vector3.Transform(previousFeet + CENTER, start), Vector3.Transform(nextFeet + CENTER, end),
            _local.Min - extent, _local.Max + extent) <= END_OF_STEP;
    }

    private static Vector3 _Extent(Matrix4x4 worldToLocal) =>
        Vector3.Abs(Vector3.TransformNormal(Vector3.UnitX * HALF_WIDTH, worldToLocal))
        + Vector3.Abs(Vector3.TransformNormal(Vector3.UnitY * HALF_HEIGHT, worldToLocal))
        + Vector3.Abs(Vector3.TransformNormal(Vector3.UnitZ * HALF_WIDTH, worldToLocal));
}
