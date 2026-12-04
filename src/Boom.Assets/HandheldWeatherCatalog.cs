using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Assets;

public static class HandheldWeatherCatalog
{
    private readonly record struct Point(float X, float Y, float Z)
    {
        public static Point From(Vector3 v) => new(v.X, v.Y, v.Z);
        public Vector3 Vector() => new(X, Y, Z);
    }

    private readonly record struct Row(float X, float Y, float Z, float W);

    private readonly record struct Transform(Row X, Row Y, Row Z, Row W)
    {
        public static Transform From(Matrix4x4 m) => new(new(m.M11, m.M12, m.M13, m.M14), new(m.M21, m.M22, m.M23, m.M24),
            new(m.M31, m.M32, m.M33, m.M34), new(m.M41, m.M42, m.M43, m.M44));
        public Matrix4x4 Matrix() => new(X.X, X.Y, X.Z, X.W, Y.X, Y.Y, Y.Z, Y.W, Z.X, Z.Y, Z.Z, Z.W, W.X, W.Y, W.Z, W.W);
    }

    private sealed record Entry(string Effect, string Model, Point Min, Point Max, Transform WorldToLocal)
    {
        public static Entry From(HandheldWeatherZone z) =>
            new(z.Effect, z.Model, Point.From(z.Volume.Min), Point.From(z.Volume.Max), Transform.From(z.Volume.Inverse));
        public HandheldWeatherZone Zone() => new(Effect, Model, new(WorldToLocal.Matrix(), Min.Vector(), Max.Vector()));
    }

    public static void Write(Stream destination, IReadOnlyList<HandheldWeatherZone> zones) =>
        JsonSerializer.Serialize(destination, zones.Select(Entry.From), AssetLink.JSON);

    public static HandheldWeatherZone[] Read(Stream source)
    {
        var entries = JsonSerializer.Deserialize<Entry?[]>(source, AssetLink.JSON) ?? throw new InvalidDataException("Empty weather catalog.");
        return entries.Select(entry => entry?.Zone() ?? throw new InvalidDataException("Missing weather volume.")).ToArray();
    }
}
