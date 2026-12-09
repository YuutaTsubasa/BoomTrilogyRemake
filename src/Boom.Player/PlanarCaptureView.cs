using System.Numerics;
using Boom.Remake.Display.Scene;

namespace Boom.Remake.Player;

internal readonly record struct PlanarSceneDepth(float Min, float Max)
{
    public static PlanarSceneDepth From(IEnumerable<Vector3> geometry) =>
        geometry.Aggregate(new PlanarSceneDepth(float.PositiveInfinity, float.NegativeInfinity),
            (range, point) => new(MathF.Min(range.Min, point.Z), MathF.Max(range.Max, point.Z)));
}

internal static class PlanarCaptureView
{
    private const float HALF = .5f, MINIMUM = 0f, MIN_PADDING = 1f, DEPTH_PADDING = .01f, MARKER_DEPTH_PRECISION = 16f;
    private const string INVALID = "The planar scene and camera must have finite renderable bounds.";

    public static SceneView Create(PlanarPreviewFrame frame, PlanarSceneDepth depth, int width, int height)
    {
        var span = depth.Max - depth.Min;
        var precision = (MathF.BitIncrement(depth.Max) - depth.Max) * MARKER_DEPTH_PRECISION;
        var padding = MathF.Max(MathF.Max(MIN_PADDING, span * DEPTH_PADDING), precision);
        var center = frame.Min + frame.Size * HALF;
        var eye = new Vector3(center, depth.Max + padding);
        var near = padding * HALF;
        var far = eye.Z - depth.Min + padding;
        var size = new Vector2(width, height) / (frame.Scale * PlanarPreviewCamera.LogicalScale(width, height));

        var fogStart = new Vector3(size * HALF, far).Length();
        var fogEnd = fogStart + fogStart;

        if (!_ValidDepth(eye.Z, depth.Max, near, far) || !_FiniteSize(size) || !_Finite(center) || !float.IsFinite(fogEnd))
            throw new InvalidDataException(INVALID);

        var view = Matrix4x4.CreateTranslation(-eye);
        var projection = Matrix4x4.CreateOrthographic(size.X, size.Y, near, far);
        var lighting = new SceneLight(Vector3.One, Vector3.UnitZ, Vector3.Zero, Vector3.Zero, fogStart, fogEnd);
        return new(view, projection, eye, lighting, Vector4.UnitW);
    }

    private static bool _ValidDepth(float eye, float front, float near, float far) =>
        eye - front >= near && near > MINIMUM && far > near && float.IsFinite(far + far);

    private static bool _FiniteSize(Vector2 size) => _Finite(size)
        && size.X > MINIMUM && size.Y > MINIMUM && _Finite(Vector2.One / (size * HALF));

    private static bool _Finite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);
}
