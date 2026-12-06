using System.Numerics;

namespace Boom.Remake.Assets;

internal static class CryCollisionPrimitives
{
    private const int CENTER = 136, EXTENT = 148, FIRST = 0, NEXT = 1, SIDES = 16, LATITUDES = 4, COMPONENT = sizeof(float);
    private const float HALF_PI = MathF.PI / 2f, AXIS_LIMIT = .8f, SPHERE_CENTER = 0f, CAP_CENTER_RADIUS = 0f;

    public static CryCollisionShape? Read(CryPhysicsData data) => data.Kind switch
    {
        CryPhysicsData.BOX => _Box(data),
        CryPhysicsData.CYLINDER or CryPhysicsData.SPHERE or CryPhysicsData.CAPSULE => _Round(data),
        _ => null
    };

    private static CryCollisionShape _Box(CryPhysicsData data)
    {
        var center = data.Vector(CENTER);
        var scale = data.Vector(EXTENT);
        var x = data.Vector(CryPhysicsData.PAYLOAD) * scale.X;
        var y = data.Vector(CryPhysicsData.PAYLOAD + CryPhysicsData.VECTOR_BYTES) * scale.Y;
        var z = data.Vector(CryPhysicsData.PAYLOAD + CryPhysicsData.VECTOR_BYTES + CryPhysicsData.VECTOR_BYTES) * scale.Z;
        var vertices = Face(x, y, z).Concat(Face(-x, z, y)).Concat(Face(y, z, x)).Concat(Face(-y, x, z))
            .Concat(Face(z, x, y)).Concat(Face(-z, y, x)).ToArray();
        return new CryCollisionShape([..vertices], [..Enumerable.Range(FIRST, vertices.Length)],
            Material: string.Empty, DefaultSlot: CryCollisionShape.NO_SLOT, FaceSlots: null);

        Vector3[] Face(Vector3 normal, Vector3 u, Vector3 v)
        {
            var mid = center + normal;
            return [mid - u - v, mid + u - v, mid + u + v, mid - u - v, mid + u + v, mid - u + v];
        }
    }

    private static CryCollisionShape _Round(CryPhysicsData data)
    {
        var center = data.Vector(CryPhysicsData.PAYLOAD);
        var afterCenter = CryPhysicsData.PAYLOAD + CryPhysicsData.VECTOR_BYTES;
        var sphere = data.Kind == CryPhysicsData.SPHERE;
        var axis = sphere ? Vector3.UnitZ : Vector3.Normalize(data.Vector(afterCenter));
        var radiusAt = sphere ? afterCenter : afterCenter + CryPhysicsData.VECTOR_BYTES;
        var radius = data.Float(radiusAt);
        var height = sphere ? SPHERE_CENTER : data.Float(radiusAt + COMPONENT);
        var x = Vector3.Normalize(Vector3.Cross(MathF.Abs(axis.Z) < AXIS_LIMIT ? Vector3.UnitZ : Vector3.UnitX, axis));
        var y = Vector3.Cross(axis, x);
        var rings = new List<(float Height, float Radius)>();
        if (data.Kind == CryPhysicsData.CYLINDER)
            rings.AddRange([(-height, CAP_CENTER_RADIUS), (-height, radius), (height, radius), (height, CAP_CENTER_RADIUS)]);
        else
        {
            rings.AddRange(Enumerable.Range(FIRST, LATITUDES + NEXT).Select(i => Arc(i - LATITUDES, -height)));
            if (data.Kind == CryPhysicsData.CAPSULE)
                rings.Add((height, radius));
            rings.AddRange(Enumerable.Range(NEXT, LATITUDES).Select(i => Arc(i, height)));
        }

        var vertices = rings.SelectMany(ring => Enumerable.Range(FIRST, SIDES).Select(index =>
        {
            var angle = index * MathF.Tau / SIDES;
            return center + ring.Height * axis + ring.Radius * (MathF.Cos(angle) * x + MathF.Sin(angle) * y);
        }));
        var indices = Enumerable.Range(FIRST, rings.Count - NEXT).SelectMany(row => Enumerable.Range(FIRST, SIDES).SelectMany(index =>
        {
            var a = row * SIDES + index;
            var b = row * SIDES + (index + NEXT) % SIDES;
            return new[] { a, b, b + SIDES, a, b + SIDES, a + SIDES };
        }));
        return new CryCollisionShape([..vertices], [..indices], Material: string.Empty, DefaultSlot: CryCollisionShape.NO_SLOT, FaceSlots: null);

        (float, float) Arc(int i, float offset) => (offset + radius * MathF.Sin(i * HALF_PI / LATITUDES), radius * MathF.Cos(i * HALF_PI / LATITUDES));
    }
}
