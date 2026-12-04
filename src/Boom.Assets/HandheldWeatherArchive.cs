using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Boom.Remake.IO;

namespace Boom.Remake.Assets;

public sealed record HandheldWeatherZone(string Effect, string Model, HandheldWeatherVolume Volume);

public static class HandheldWeatherArchive
{
    private sealed record Bounds(uint Id, Vector3 Min, Vector3 Max);
    private const string VOLUME = "VOLB", HEADER = "VOLH", TAG = "TAG2", INSTANCE = "VINS", PLACEMENT = "VINH";
    private const string ENTITY = "EPFF", ENTITY_HEADER = "EPFH", DOCUMENT = "EPFD", ENTITY_NAME = "Name", GEOMETRY = "geometry3D";
    private const string EFFECTS = "/Effects/", ENTITIES_SUFFIX = "_Entities.xmb";
    private const int ID = 1, MIN = 77, MAX = 89, COMPONENT = sizeof(float), VECTOR = COMPONENT * 3, WORD = sizeof(uint);
    private const int RIGHT = 2, FORWARD = 14, POSITION = 26, SCALE = 38, FLAGS = 50, DEFINITION = 58;
    private const int PATH = 1, PATH_BYTES = 64, START = 0, PLACED_BIT = 0, FLAG_WIDTH = 1, ONE = 1, MATCH_LIMIT = 2;
    private const int TABLE = 29, NAME_BYTES = 64, MAX_TAG_PREFIX = TABLE + ushort.MaxValue + ushort.MaxValue + NAME_BYTES;
    private const byte TERMINATOR = 0;
    private const char NATIVE_SEPARATOR = '\\', ARCHIVE_SEPARATOR = '/';

    public static HandheldWeatherZone[] Read(Stream source, long length, string effect)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(effect);
        var archive = new HandheldArchiveDirectory(source, length);
        var groups = archive.World().Where(c => c.Tag is VOLUME or INSTANCE or ENTITY).ToLookup(c => c.Tag);
        var definitions = groups[VOLUME].Where(v => archive.Children(v).Where(c => c.Tag == TAG).Any(c =>
            HandheldStageTag.ReadWeatherEffect(_Prefix(source, c, (int)Math.Min(c.Bytes, MAX_TAG_PREFIX))) == effect))
            .Select(v => _Bounds(_Prefix(source, archive.Child(v, HEADER), MAX + VECTOR))).ToDictionary(v => v.Id);
        if (definitions.Count == START)
            return [];

        var suffix = EFFECTS + effect + ENTITIES_SUFFIX;
        var entities = groups[ENTITY].Where(e => _Path(_Prefix(source, archive.Child(e, ENTITY_HEADER), PATH + PATH_BYTES))
            .EndsWith(suffix, StringComparison.OrdinalIgnoreCase)).Take(MATCH_LIMIT).ToArray();
        if (entities is not [var entity])
            throw new InvalidDataException($"Expected one embedded weather entity for {effect}.");

        var doc = archive.Child(entity, DOCUMENT);
        var nodes = HandheldScriptReader.Read(_Prefix(source, doc, checked((int)doc.Bytes)));
        var models = nodes.SelectMany(n => n.Descendants().Prepend(n)).Where(n => n.Attribute(ENTITY_NAME)?.Text == effect)
            .Select(n => n.Attribute(GEOMETRY)?.Text).Take(MATCH_LIMIT).ToArray();
        if (models is not [string model] || string.IsNullOrEmpty(model))
            throw new InvalidDataException($"Expected one geometry binding for {effect}.");

        return groups[INSTANCE].Select(i =>
        {
            var data = _Prefix(source, archive.Child(i, PLACEMENT), DEFINITION + WORD);
            var id = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(DEFINITION));
            var flags = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(FLAGS));
            if (!definitions.TryGetValue(id, out var box) || BitHelper.ReadField(flags, PLACED_BIT, FLAG_WIDTH) == START)
                return null;

            var right = _Vector(data.AsSpan(RIGHT));
            var z = _Vector(data.AsSpan(FORWARD));
            var pos = _Vector(data.AsSpan(POSITION));
            var scale = _Vector(data.AsSpan(SCALE));
            var up = Vector3.Cross(z, right) * scale.Y;
            right *= scale.X;
            z *= scale.Z;
            var placement = new Matrix4x4(right.X, right.Y, right.Z, START, up.X, up.Y, up.Z, START,
                z.X, z.Y, z.Z, START, pos.X, pos.Y, pos.Z, ONE);
            if (!Matrix4x4.Invert(placement, out var inverse))
                throw new InvalidDataException($"Singular weather volume for {effect}.");

            return new HandheldWeatherZone(effect, model, new(inverse, box.Min, box.Max));
        }).OfType<HandheldWeatherZone>().ToArray();
    }

    private static Bounds _Bounds(byte[] data) => new(BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(ID)),
        _Vector(data.AsSpan(MIN)), _Vector(data.AsSpan(MAX)));

    private static Vector3 _Vector(ReadOnlySpan<byte> data) => new(BinaryPrimitives.ReadSingleLittleEndian(data),
        BinaryPrimitives.ReadSingleLittleEndian(data[COMPONENT..]), BinaryPrimitives.ReadSingleLittleEndian(data[(COMPONENT + COMPONENT)..]));

    private static string _Path(ReadOnlySpan<byte> data)
    {
        var path = data[PATH..];
        var end = path.IndexOf(TERMINATOR);
        return Encoding.ASCII.GetString(end < START ? path : path[..end]).Replace(NATIVE_SEPARATOR, ARCHIVE_SEPARATOR);
    }

    private static byte[] _Prefix(Stream source, HandheldChunkRegion region, int bytes)
    {
        if (bytes > region.Bytes)
            throw new InvalidDataException($"Truncated weather {region.Tag}.");

        var data = new byte[bytes];
        source.Position = region.Offset;
        source.ReadExactly(data);
        return data;
    }
}
