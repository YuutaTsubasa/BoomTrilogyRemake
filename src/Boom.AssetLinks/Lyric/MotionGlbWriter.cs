using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Boom.Remake.Assets.Lyric;

internal sealed class MotionGlbWriter : IDisposable
{
    private sealed record Field(int Offset, int Length, int Count, string Type, float? Min, float? Max);
    private const int EMBEDDED_BUFFER = 0, FIRST_FIELD = 0, WORD = sizeof(int), HEADER_SIZE = 12, CHUNK_HEADER = 8;
    private const int MAGIC = 0x46546C67, VERSION = 2, JSON = 0x4E4F534A, BIN = 0x004E4942;
    private const byte SPACE = 0x20, PAD = 0;
    private const string BUFFER = "buffer", BUFFERS = "buffers", VIEWS = "bufferViews", ACCESSORS = "accessors", ANIMATIONS = "animations";
    private const string LENGTH = "byteLength", OFFSET = "byteOffset", VIEW = "bufferView", TYPE = "type", COMPONENT = "componentType";
    private const string COUNT = "count", MIN = "min", MAX = "max";
    private readonly JsonObject _root;
    private readonly MemoryStream _bin = new();
    private readonly List<Field> _fields = [];
    private readonly int _oldAccessors, _oldViews;

    public MotionGlbWriter(JsonObject root, ReadOnlyMemory<byte> binary)
    {
        _root = root;
        _oldAccessors = root[ACCESSORS]!.AsArray().Count;
        _oldViews = root[VIEWS]!.AsArray().Count;
        _bin.Write(binary.Span);
        _Pad(_bin, PAD);
    }

    public void Dispose() => _bin.Dispose();

    public int Append<T>(T[] values, string type, float? min = null, float? max = null) where T : unmanaged
    {
        var bytes = MemoryMarshal.AsBytes(values.AsSpan());
        var index = _oldAccessors + _fields.Count;
        _fields.Add(new(checked((int)_bin.Length), bytes.Length, values.Length, type, min, max));
        _bin.Write(bytes);
        return index;
    }

    public void Write(Stream output, object[] animations)
    {
        using var json = new MemoryStream();
        using (var writer = new Utf8JsonWriter(json))
        {
            _root[BUFFERS]![EMBEDDED_BUFFER]![LENGTH] = _bin.Length;
            writer.WriteStartObject();
            Array.ForEach(_root.Where(p => p.Key is not (VIEWS or ACCESSORS or ANIMATIONS)).ToArray(), pair =>
            {
                writer.WritePropertyName(pair.Key);
                JsonSerializer.Serialize(writer, pair.Value);
            });
            Extend(VIEWS, (field, _) =>
            {
                writer.WriteNumber(BUFFER, EMBEDDED_BUFFER);
                writer.WriteNumber(OFFSET, field.Offset);
                writer.WriteNumber(LENGTH, field.Length);
            });
            Extend(ACCESSORS, (field, index) =>
            {
                writer.WriteNumber(VIEW, _oldViews + index);
                writer.WriteNumber(COMPONENT, GlbData.FLOAT);
                writer.WriteNumber(COUNT, field.Count);
                writer.WriteString(TYPE, field.Type);
                if (field.Min is float min && field.Max is float max)
                {
                    writer.WriteStartArray(MIN); writer.WriteNumberValue(min); writer.WriteEndArray();
                    writer.WriteStartArray(MAX); writer.WriteNumberValue(max); writer.WriteEndArray();
                }
            });
            writer.WritePropertyName(ANIMATIONS);
            JsonSerializer.Serialize(writer, animations);
            writer.WriteEndObject();

            void Extend(string property, Action<Field, int> append)
            {
                writer.WriteStartArray(property);
                Array.ForEach(_root[property]!.AsArray().ToArray(), entry => JsonSerializer.Serialize(writer, entry));
                var index = FIRST_FIELD;
                _fields.ForEach(field =>
                {
                    writer.WriteStartObject();
                    append(field, index++);
                    writer.WriteEndObject();
                });
                writer.WriteEndArray();
            }
        }
        _Pad(json, SPACE);
        var length = checked((int)(HEADER_SIZE + CHUNK_HEADER + json.Length + CHUNK_HEADER + _bin.Length));
        Number(MAGIC); Number(VERSION); Number(length);
        Chunk(JSON, json);
        Chunk(BIN, _bin);

        void Number(int value)
        {
            Span<byte> bytes = stackalloc byte[WORD];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
            output.Write(bytes);
        }

        void Chunk(int type, MemoryStream stream)
        {
            Number(checked((int)stream.Length)); Number(type);
            stream.WriteTo(output);
        }
    }

    private static void _Pad(MemoryStream stream, byte value)
    {
        var count = (int)((WORD - stream.Length % WORD) % WORD);
        stream.Write(Enumerable.Repeat(value, count).ToArray());
    }
}
