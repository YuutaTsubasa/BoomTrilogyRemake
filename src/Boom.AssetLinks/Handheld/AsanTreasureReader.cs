using System.Buffers.Binary;
using System.Text;
using Boom.Remake.IO;

namespace Boom.Remake.Assets.Handheld;

public static class AsanTreasureReader
{
    private const string WORLD = "ASWW", FORM = "FORM", PROFILE = "PROF", INSTANCE = "GINS", HEADER = "GINH", TAG = "TAG2";
    private const string BLUEPRINT = "BlueprintBoxA", SHARD = "CrystalShardBoxA", PAINTING = "PaintingItemPod", HAMMER = "HammerItemPod", JUNK = "JunkItemPod";
    private const int FLAGS = 50, NAME = 62, NAME_BYTES = 32, PLACED_BIT = 0, FLAG_WIDTH = 1, START = 0, MISSING = -1;
    private const int CLASS = 1, COUNT = 9, OFFSETS = 13, VALUES = 15, TABLE = 29, WORD = sizeof(uint), SHORT = sizeof(ushort);
    private const uint ITEM = 0x04b6fb5b, PREFAB = 0x79f40122;
    private static readonly Dictionary<uint, string> KINDS = new[] { BLUEPRINT, SHARD, PAINTING, HAMMER, JUNK }.ToDictionary(HandheldNameHash.Compute);

    public static Dictionary<string, string> Read(Stream source, long length)
    {
        var chunks = new AsanChunks(source);
        var file = new Chunk(string.Empty, source.Position, length);
        var form = chunks.Child(chunks.Child(file, WORLD), FORM);
        var items = new Dictionary<string, string>();
        var instances = chunks.Children(form).Where(c => c.Tag == PROFILE).SelectMany(chunks.Children).Where(c => c.Tag == INSTANCE);
        Array.ForEach(instances.ToArray(), instance =>
        {
            var header = chunks.Child(instance, HEADER);
            if (header.Bytes < NAME + NAME_BYTES)
                throw new InvalidDataException("Truncated scene instance header.");

            Span<byte> fields = stackalloc byte[NAME + NAME_BYTES];
            source.Position = header.Offset;
            source.ReadExactly(fields);
            if (BitHelper.ReadField(BinaryPrimitives.ReadUInt32LittleEndian(fields[FLAGS..]), PLACED_BIT, FLAG_WIDTH) == START)
                return;

            var kind = chunks.Children(instance).Where(c => c.Tag == TAG).Select(c => _Kind(source, c)).FirstOrDefault(value => value != null);
            if (kind is null)
                return;

            var name = fields[NAME..];
            var end = name.IndexOf((byte)START);
            var key = Encoding.ASCII.GetString(end < START ? name : name[..end]);
            if (items.TryGetValue(key, out var previous) && kind != previous)
                throw new InvalidDataException($"Treasure {key} has conflicting prefabs.");

            items[key] = kind;
        });
        return items;
    }

    private static string? _Kind(Stream source, Chunk tag)
    {
        if (tag.Bytes < CLASS + WORD)
            throw new InvalidDataException("Truncated scene tag.");

        Span<byte> prefix = stackalloc byte[TABLE];
        source.Position = tag.Offset;
        source.ReadExactly(prefix[..(CLASS + WORD)]);
        if (BinaryPrimitives.ReadUInt32LittleEndian(prefix[CLASS..]) != ITEM)
            return null;

        if (tag.Bytes < TABLE)
            throw new InvalidDataException("Truncated item tag header.");

        source.ReadExactly(prefix[(CLASS + WORD)..]);
        var count = BinaryPrimitives.ReadUInt32LittleEndian(prefix[COUNT..]);
        var offsets = TABLE + BinaryPrimitives.ReadUInt16LittleEndian(prefix[OFFSETS..]);
        var values = TABLE + BinaryPrimitives.ReadUInt16LittleEndian(prefix[VALUES..]);
        if (count > (tag.Bytes - TABLE) / WORD || offsets > tag.Bytes || count > (tag.Bytes - offsets) / SHORT || values > tag.Bytes)
            throw new InvalidDataException("Invalid item tag attribute table.");

        var index = Enumerable.Range(START, checked((int)count)).FirstOrDefault(i => WordAt(TABLE + (long)i * WORD) == PREFAB, MISSING);
        if (index == MISSING)
            return null;

        source.Position = tag.Offset + offsets + (long)index * SHORT;
        Span<byte> slot = stackalloc byte[SHORT];
        source.ReadExactly(slot);
        var at = values + BinaryPrimitives.ReadUInt16LittleEndian(slot);
        if (at > tag.Bytes - WORD)
            throw new InvalidDataException("Item prefab exceeds its tag.");

        return KINDS.GetValueOrDefault(WordAt(at));

        uint WordAt(long position)
        {
            source.Position = tag.Offset + position;
            Span<byte> value = stackalloc byte[WORD];
            source.ReadExactly(value);
            return BinaryPrimitives.ReadUInt32LittleEndian(value);
        }
    }
}
