using System.Buffers.Binary;
using System.Text;

namespace Boom.Remake.Assets;

public static class HandheldStageTag
{
    private const int CLASS = 1, COUNT = 9, OFFSETS = 13, VALUES = 15, TABLE = 29;
    private const int WORD = sizeof(uint), UINT16_BYTES = sizeof(ushort), MISSING = -1;
    private const int FIRST = 0;
    private const uint DAMAGE_VOLUME = 0xbbf9fa56, DAMAGE_TYPE = 0xb32db729, WATER = 2;

    public static bool IsDamageWater(ReadOnlyMemory<byte> payload) => ReadUInt32(payload, DAMAGE_VOLUME, DAMAGE_TYPE) == WATER;

    public static uint? ReadUInt32(ReadOnlyMemory<byte> payload, uint kind, uint key)
    {
        if (_Field(payload, kind, key) is not {} field)
            return null;

        return field.Length >= WORD ? BinaryPrimitives.ReadUInt32LittleEndian(field.Span) : throw new InvalidDataException("Truncated handheld TAG2 word.");
    }

    public static string? ReadText(ReadOnlyMemory<byte> payload, uint kind, uint key)
    {
        if (_Field(payload, kind, key) is not {} field)
            return null;

        var end = field.Span.IndexOf((byte)FIRST);
        return Encoding.ASCII.GetString(end < FIRST ? field.Span : field.Span[..end]);
    }

    private static ReadOnlyMemory<byte>? _Field(ReadOnlyMemory<byte> payload, uint kind, uint key)
    {
        if (payload.Length < CLASS + WORD)
            throw new InvalidDataException("Truncated handheld TAG2 class.");

        if (ReadWord(CLASS) != kind)
            return null;

        if (payload.Length < TABLE)
            throw new InvalidDataException("Truncated handheld TAG2 header.");

        var count = ReadWord(COUNT);
        var offsets = ReadShort(OFFSETS);
        var values = ReadShort(VALUES);
        if (values < offsets || values > payload.Length - TABLE || count > offsets / WORD || count > (values - offsets) / UINT16_BYTES)
            throw new InvalidDataException("Invalid handheld TAG2 attribute table.");

        var indices = Enumerable.Range(FIRST, (int)count);
        var index = indices.FirstOrDefault(i => ReadWord(TABLE + i * WORD) == key, MISSING);
        if (index == MISSING)
            return null;

        var start = ValueOffset(index);
        var length = payload.Length - TABLE - values;
        var end = indices.Select(ValueOffset).Where(offset => offset > start).DefaultIfEmpty(length).Min();
        if (end > length || start > end)
            throw new InvalidDataException("Invalid handheld TAG2 field bounds.");

        return payload.Slice(TABLE + values + start, end - start);

        uint ReadWord(int at) => BinaryPrimitives.ReadUInt32LittleEndian(payload.Span[at..]);
        int ReadShort(int at) => BinaryPrimitives.ReadUInt16LittleEndian(payload.Span[at..]);
        int ValueOffset(int i) => ReadShort(TABLE + offsets + i * UINT16_BYTES);
    }
}
