using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

internal static class CryLeashImporter
{
    private const int VERSION = 23, EMPTY_SECTIONS = 5, EMPTY = 0, COUNT_SIZE = sizeof(int), NAME_BYTE = sizeof(byte), POINT_BYTES = sizeof(float) * 3;
    private const int MIN_CLOSED_POINTS = 4;
    private const string PROPERTIES = "Properties", ZONE = "s_LeashZone";

    public static ImmutableArray<ArenaLeash> Read(byte[] bytes, IEnumerable<int> points, CryMissionScene scene)
    {
        using var data = new MemoryStream(bytes, false);
        using var reader = new BinaryReader(data);
        if (reader.ReadInt32() != VERSION || Enumerable.Range(EMPTY, EMPTY_SECTIONS).Any(_ => reader.ReadInt32() != EMPTY))
            throw new InvalidDataException("Unexpected Wii U AI area format.");

        var zones = new Dictionary<string, ImmutableArray<Vector3>>(StringComparer.OrdinalIgnoreCase);
        Array.ForEach(Enumerable.Range(EMPTY, Count(COUNT_SIZE)).ToArray(), _ =>
        {
            var name = Encoding.UTF8.GetString(reader.ReadBytes(Count(NAME_BYTE)));
            var vertices = Enumerable.Range(EMPTY, Count(POINT_BYTES)).Select(_ => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle())).ToImmutableArray();
            reader.ReadInt32();
            reader.ReadInt32();
            if (reader.ReadBoolean() && vertices.Length >= MIN_CLOSED_POINTS && vertices.First().X == vertices.Last().X && vertices.First().Y == vertices.Last().Y)
                zones[name] = vertices;
        });
        return [..points.Distinct().Select(point =>
        {
            var name = (string?)scene.ById(point.ToString(System.Globalization.CultureInfo.InvariantCulture))?.Element(PROPERTIES)?.Attribute(ZONE);
            return name != null && zones.TryGetValue(name, out var vertices) ? new ArenaLeash(point, vertices) : null;
        }).OfType<ArenaLeash>()];

        int Count(int stride)
        {
            var count = reader.ReadInt32();
            return count >= EMPTY && count <= (data.Length - data.Position) / stride ? count : throw new InvalidDataException("Invalid Wii U AI area length.");
        }
    }
}
