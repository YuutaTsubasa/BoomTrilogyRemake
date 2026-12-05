using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Assets;

public readonly record struct VertexSkin(int A, int B, int C, int D, Vector4 Weights)
{
    private readonly record struct JointSet(ushort A, ushort B, ushort C, ushort D);
    private const string JOINTS = "JOINTS_0", WEIGHTS = "WEIGHTS_0", VEC4 = "VEC4";
    private const float UNIT = 1f, WEIGHT_TOLERANCE = 0.01f;

    public bool Fits(int bones) => _Joins(bones) && Vector4.Min(Weights, Vector4.Zero) == Vector4.Zero
        && MathF.Abs(Vector4.Dot(Weights, Vector4.One) - UNIT) <= WEIGHT_TOLERANCE;

    private bool _Joins(int bones) => A < bones && B < bones && C < bones && D < bones;

    public Vector3 Apply(Vector3 position, Matrix4x4[] pose) =>
        Vector3.Transform(position, pose[A]) * Weights.X + Vector3.Transform(position, pose[B]) * Weights.Y
        + Vector3.Transform(position, pose[C]) * Weights.Z + Vector3.Transform(position, pose[D]) * Weights.W;

    public Vector3 ApplyNormal(Vector3 normal, Matrix4x4[] pose) =>
        Vector3.TransformNormal(normal, pose[A]) * Weights.X + Vector3.TransformNormal(normal, pose[B]) * Weights.Y
        + Vector3.TransformNormal(normal, pose[C]) * Weights.Z + Vector3.TransformNormal(normal, pose[D]) * Weights.W;

    internal static (int Joints, int Weights) Indices(JsonElement attributes) =>
        (attributes.GetProperty(JOINTS).GetInt32(), attributes.GetProperty(WEIGHTS).GetInt32());

    internal static VertexSkin[] Read(GlbData data, (int Joints, int Weights) indices, int count)
    {
        var joints = data.Read<JointSet>(indices.Joints, VEC4, GlbData.UNSIGNED_SHORT, count);
        var weights = data.Read<Vector4>(indices.Weights, VEC4, GlbData.FLOAT, count);
        return joints.Zip(weights, (j, w) => new VertexSkin(j.A, j.B, j.C, j.D, w)).ToArray();
    }
}
