using System.Numerics;

namespace Boom.Remake.Display.Scene;

public readonly record struct SceneFrustum(Vector4[] Planes)
{

    public static SceneFrustum From(Matrix4x4 m)
    {
        var x = new Vector4(m.M11, m.M21, m.M31, m.M41);
        var y = new Vector4(m.M12, m.M22, m.M32, m.M42);
        var z = new Vector4(m.M13, m.M23, m.M33, m.M43);
        var w = new Vector4(m.M14, m.M24, m.M34, m.M44);
        return new([w + x, w - x, w + y, w - y, z, w - z]);
    }

    public bool Contains(SceneModel model, Matrix4x4 world)
    {
        var center = Vector3.Transform(model.Center, world);
        var scale = MathF.Max(new Vector3(world.M11, world.M12, world.M13).Length(),
            MathF.Max(new Vector3(world.M21, world.M22, world.M23).Length(), new Vector3(world.M31, world.M32, world.M33).Length()));
        var radius = model.Radius * scale;
        return Planes.All(plane => Vector3.Dot(new(plane.X, plane.Y, plane.Z), center) + plane.W
            >= -radius * new Vector3(plane.X, plane.Y, plane.Z).Length());
    }
}
