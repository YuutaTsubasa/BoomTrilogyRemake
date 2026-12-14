using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using Boom.Remake.Engine;

namespace Boom.Remake.Assets.Handheld;

internal readonly record struct HandheldCollisionEdge(Vector3 Start, Vector3 End, Vector3 Normal, int Previous, int Next)
{
    internal PlanarTerrainEdge ToPlanar() => new(new(Start.X, Start.Y), new(End.X, End.Y), new(Normal.X, Normal.Y));
}

internal readonly record struct HandheldCollisionLayer(Vector3 Min, Vector3 Max, ImmutableArray<HandheldCollisionEdge> Edges)
{
    internal PlanarCollisionLayer ToPlanar() =>
        new(new(Min.X, Min.Y), new(Max.X, Max.Y), Min.Z, Max.Z, Edges.Select(edge => edge.ToPlanar()).ToImmutableArray());
}

internal static class HandheldCollision
{
    private const int VERSION = 2, EDGE_SECTION = 7, HEADER_BYTES = 32, EDGE_BYTES = 72, FIRST = 0;
    private const int EDGE_METRICS_BYTES = 3 * sizeof(float);
    private const int FILE_HEADER = sizeof(int) * 2;

    internal static ImmutableArray<HandheldCollisionLayer> Read(Stream source, long length)
    {
        var end = checked(source.Position + length);
        using var reader = new BinaryReader(source, Encoding.UTF8, leaveOpen: true);
        if (length < FILE_HEADER || reader.ReadInt32() != VERSION)
            throw new InvalidDataException("Expected version 2 handheld collision.");

        var count = Count(HEADER_BYTES);
        var layers = Enumerable.Range(FIRST, count).Select(_ => Layer()).ToImmutableArray();
        if (source.Position != end)
            throw new InvalidDataException("Trailing handheld collision data.");

        return layers;

        int Count(int size)
        {
            var value = reader.ReadInt32();
            if (value <= FIRST || value > (end - source.Position) / size)
                throw new InvalidDataException("Invalid handheld collision record count.");

            return value;
        }

        HandheldCollisionLayer Layer()
        {
            if (end - source.Position < HEADER_BYTES || reader.ReadInt32() != EDGE_SECTION)
                throw new InvalidDataException("Invalid handheld collision section.");

            var edges = Count(EDGE_BYTES);
            var min = Point();
            var max = Point();
            if (min.X > max.X || min.Y > max.Y || min.Z > max.Z || edges > (end - source.Position) / EDGE_BYTES)
                throw new InvalidDataException("Invalid handheld collision layer bounds or edge count.");

            return new(min, max, [.. Enumerable.Range(FIRST, edges).Select(_ => Edge())]);
        }

        HandheldCollisionEdge Edge()
        {
            var start = Point();
            var finish = Point();
            _ = Point();
            var normal = Point();
            source.Position += EDGE_METRICS_BYTES;
            var previous = reader.ReadInt32();
            var next = reader.ReadInt32();
            _ = reader.ReadInt32();
            return new(start, finish, normal, previous, next);
        }

        Vector3 Point()
        {
            var p = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z))
                throw new InvalidDataException("Nonfinite handheld collision coordinate.");

            return p;
        }
    }
}
