using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;

namespace Boom.Remake.Assets;

public static class CryTerrainBrushes
{
    private const int FIRST = 0, TERRAIN_VERSION = 24, HEIGHTMAP_SIZE = 8, UNIT_SIZE = 12, GROUP_COUNT = 32, GROUP_NAMES = 36, MODEL_NAMES = 40;
    private const int GROUP_SIZE = 336, NAME_BYTES = 256, WORD = sizeof(int), ROOT_BOUNDS = 4, AXES = 3, BOX_COMPONENTS = 6;
    private const int INDOOR_VERSION = 6, INDOOR_HEADER = 20, AREA_COUNT = 8, PORTAL_COUNT = 12, OCCLUDER_COUNT = 16;
    private const int AREA_VERSION = 2, AREA_HEADER = 260, AREA_OBJECT_BYTES = 84, POINT_BYTES = AXES * sizeof(float);
    private const char TERMINATOR = '\0';

    public static ImmutableArray<Brush> Read(ReadOnlyMemory<byte> terrain, ReadOnlyMemory<byte>? indoor = null)
    {
        if (terrain.Length < MODEL_NAMES || terrain.Span[FIRST] != TERRAIN_VERSION)
            throw new InvalidDataException("Invalid Wii U terrain header.");

        var groups = _Int(terrain, GROUP_COUNT);
        var modelsAt = _End(terrain, MODEL_NAMES, groups, GROUP_SIZE);
        var models = _Int(terrain, modelsAt - WORD);
        var afterNames = _End(terrain, modelsAt, models, NAME_BYTES);
        var plants = _Names(terrain, GROUP_NAMES, groups, GROUP_SIZE);
        var names = _Names(terrain, modelsAt, models, NAME_BYTES);
        var extent = checked(_Int(terrain, HEIGHTMAP_SIZE) * _Int(terrain, UNIT_SIZE));
        var bounds = new byte[BOX_COMPONENTS * WORD];
        Array.ForEach(Enumerable.Range(AXES, AXES).ToArray(), axis => BinaryPrimitives.WriteSingleLittleEndian(bounds.AsSpan(axis * WORD), extent));
        var boundsAt = terrain.Span[afterNames..].IndexOf(bounds);
        if (boundsAt < ROOT_BOUNDS)
            throw new InvalidDataException("Terrain octree root is missing.");

        var brushes = ImmutableArray.CreateBuilder<Brush>();
        var tree = new CryTerrainOctree(names, plants, brushes);
        var end = tree.Read(terrain, afterNames + boundsAt - ROOT_BOUNDS, terrain.Length);
        if (end != terrain.Length)
            throw new InvalidDataException("Trailing terrain octree data.");

        if (indoor is {} areas)
            _Indoor(areas, tree);

        return brushes.ToImmutable();
    }

    private static void _Indoor(ReadOnlyMemory<byte> data, CryTerrainOctree tree)
    {
        if (data.Length < INDOOR_HEADER || _Int(data, FIRST) != INDOOR_VERSION || _Int(data, WORD) != data.Length)
            throw new InvalidDataException("Invalid indoor area file.");

        var counts = new[] { _Int(data, AREA_COUNT), _Int(data, PORTAL_COUNT), _Int(data, OCCLUDER_COUNT) };
        if (counts.Any(count => count < FIRST) || counts.Sum(count => (long)count) > (data.Length - INDOOR_HEADER) / (AREA_HEADER + WORD))
            throw new InvalidDataException("Invalid indoor area counts.");

        var end = Enumerable.Range(FIRST, counts.Sum()).Aggregate(INDOOR_HEADER, (cursor, _) =>
        {
            if (cursor > data.Length - AREA_HEADER - WORD || _Int(data, cursor) != AREA_VERSION)
                throw new InvalidDataException("Invalid indoor area header.");

            var size = _Int(data, cursor + AREA_OBJECT_BYTES);
            var points = _Int(data, cursor + AREA_HEADER);
            var start = _End(data, cursor + AREA_HEADER + WORD, points, POINT_BYTES);
            if (size < FIRST || size > data.Length - start || size != FIRST && tree.Read(data, start, start + size) != start + size)
                throw new InvalidDataException("Invalid indoor object tree size.");

            return start + size;
        });
        if (end != data.Length)
            throw new InvalidDataException("Trailing indoor area data.");
    }

    private static string[] _Names(ReadOnlyMemory<byte> bytes, int first, int count, int stride) =>
        Enumerable.Range(FIRST, count).Select(i => Encoding.UTF8.GetString(bytes.Span.Slice(first + i * stride, NAME_BYTES)).TrimEnd(TERMINATOR)).ToArray();

    private static int _End(ReadOnlyMemory<byte> bytes, int start, int count, int stride) => count >= FIRST && count <= (bytes.Length - start) / stride
        ? start + count * stride : throw new InvalidDataException("Invalid terrain table length.");

    private static int _Int(ReadOnlyMemory<byte> bytes, int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes.Span[at..]);
}
