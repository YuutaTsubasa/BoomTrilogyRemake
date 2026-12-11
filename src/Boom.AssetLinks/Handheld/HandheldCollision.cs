using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using Boom.Remake.Engine;

namespace Boom.Remake.Assets.Handheld;

internal static class HandheldCollision
{
    private const int VERSION = 2, EDGE_SECTION = 7, HEADER_BYTES = 32, EDGE_BYTES = 72, FIRST = 0;
    private const int EDGE_TAIL = 3 * sizeof(float) + 3 * sizeof(int);
    private const int FILE_HEADER = sizeof(int) * 2;

    public static ImmutableArray<PlanarCollisionLayer> Read(Stream source, long length)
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

        PlanarCollisionLayer Layer()
        {
            if (end - source.Position < HEADER_BYTES || reader.ReadInt32() != EDGE_SECTION)
                throw new InvalidDataException("Invalid handheld collision section.");

            var edges = Count(EDGE_BYTES);
            var min = Point();
            var max = Point();
            if (min.X > max.X || min.Y > max.Y || min.Z > max.Z || edges > (end - source.Position) / EDGE_BYTES)
                throw new InvalidDataException("Invalid handheld collision layer bounds or edge count.");

            return new(new(min.X, min.Y), new(max.X, max.Y), min.Z, max.Z, [.. Enumerable.Range(FIRST, edges).Select(_ => Edge())]);
        }

        PlanarTerrainEdge Edge()
        {
            var start = Point();
            var finish = Point();
            _ = Point();
            var normal = Point();
            source.Position += EDGE_TAIL;
            return new(new(start.X, start.Y), new(finish.X, finish.Y), new(normal.X, normal.Y));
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
