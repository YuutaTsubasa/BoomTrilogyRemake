using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Boom.Remake.Assets;

internal sealed class GlbData(JsonElement root, ReadOnlyMemory<byte> binary)
{
    private const string ACCESSORS = "accessors", BUFFER_VIEWS = "bufferViews", COUNT = "count";
    private const string BUFFER = "buffer", OFFSET = "byteOffset", LENGTH_BYTES = "byteLength";
    private const string VIEW = "bufferView", ACCESSOR_TYPE = "type", COMPONENT = "componentType";
    private const string SPARSE = "sparse", STRIDE = "byteStride", SCALAR = "SCALAR";
    private const string BUFFERS = "buffers", URI = "uri", NORMALIZED = "normalized";
    public const int FLOAT = 5126, UNSIGNED_SHORT = 5123;
    private const int START = 0, EMBEDDED_BUFFERS = 1;
    private const int UINT = 5125, WORD = sizeof(int), HEADER = 20, TOTAL_LENGTH_AT = 8, CHUNK_HEADER = 8, JSON_LENGTH_AT = 12, JSON_TAG_AT = 16;
    private const int MAGIC = 0x46546C67, VERSION = 2, JSON = 0x4E4F534A, BIN = 0x004E4942;
    private readonly JsonElement[] _accessors = root.GetProperty(ACCESSORS).EnumerateArray().ToArray();
    private readonly JsonElement[] _views = root.GetProperty(BUFFER_VIEWS).EnumerateArray().ToArray();
    public ReadOnlyMemory<byte> Binary { get; } = binary;
    public JsonElement Root { get; } = root;

    public static void Validate(string name, ReadOnlyMemory<byte> bytes)
    {
        try
        {
            Open(name, bytes, data =>
            {
                Array.ForEach(data._views, view => data._View(view));
                return true;
            });
        }
        catch (InvalidDataException error) { throw new InvalidDataException($"Invalid GLB {name}: {error.Message}", error); }
    }

    public static T Open<T>(string name, ReadOnlyMemory<byte> bytes, Func<GlbData, T> decode)
    {
        int Word(int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes.Span[at..]);
        if (bytes.Length < HEADER + CHUNK_HEADER || Word(START) != MAGIC || Word(WORD) != VERSION
            || Word(TOTAL_LENGTH_AT) != bytes.Length || Word(JSON_TAG_AT) != JSON || Word(JSON_LENGTH_AT) < START
            || Word(JSON_LENGTH_AT) > bytes.Length - HEADER - CHUNK_HEADER)
            throw new InvalidDataException("Invalid GLB header: " + name);

        var end = HEADER + Word(JSON_LENGTH_AT);
        if (Word(end + WORD) != BIN || Word(end) != bytes.Length - end - CHUNK_HEADER)
            throw new InvalidDataException("Invalid GLB binary chunk: " + name);

        try
        {
            using var document = JsonDocument.Parse(bytes.Slice(HEADER, Word(JSON_LENGTH_AT)));
            var buffers = document.RootElement.GetProperty(BUFFERS);
            if (buffers.GetArrayLength() != EMBEDDED_BUFFERS || buffers[START].TryGetProperty(URI, out _))
                throw new InvalidDataException("Expected one embedded GLB buffer.");

            var length = buffers[START].GetProperty(LENGTH_BYTES).GetInt32();
            var payload = bytes[(end + CHUNK_HEADER)..];
            if (length < START || length > payload.Length || payload.Length - length >= WORD)
                throw new InvalidDataException("GLB buffer length does not match its chunk.");

            return decode(new(document.RootElement, payload[..length]));
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException
            or IndexOutOfRangeException or ArgumentException or OverflowException or FormatException)
        {
            throw new InvalidDataException("Invalid GLB data: " + name, error);
        }
    }

    public int Count(JsonElement index) => _accessors[index.GetInt32()].GetProperty(COUNT).GetInt32();

    public ReadOnlyMemory<byte> View(int index) => _View(_views[index]);

    private ReadOnlyMemory<byte> _View(JsonElement view)
    {
        if (view.GetProperty(BUFFER).GetInt32() != START)
            throw new InvalidDataException("Expected an embedded GLB buffer.");

        var offset = view.TryGetProperty(OFFSET, out var value) ? value.GetInt32() : START;
        return Binary.Slice(offset, view.GetProperty(LENGTH_BYTES).GetInt32());
    }

    public T[] Read<T>(JsonElement index, string type, int component, int count) where T : unmanaged =>
        Read<T>(index.GetInt32(), type, component, count);

    public T[] Read<T>(int index, string type, int component, int count) where T : unmanaged =>
        MemoryMarshal.Cast<byte, T>(PackedBytes<T>(index, type, component, count).Span).ToArray();

    public ReadOnlyMemory<byte> PackedBytes<T>(int index, string type, int component, int count) where T : unmanaged
    {
        var accessor = _accessors[index];
        var view = accessor.GetProperty(VIEW).GetInt32();
        var bytes = View(view);
        if (accessor.GetProperty(ACCESSOR_TYPE).GetString() != type || accessor.GetProperty(COMPONENT).GetInt32() != component
            || accessor.GetProperty(COUNT).GetInt32() != count || bytes.Length != checked(count * Unsafe.SizeOf<T>())
            || accessor.TryGetProperty(OFFSET, out var offset) && offset.GetInt32() != START
            || accessor.TryGetProperty(NORMALIZED, out var normalized) && normalized.GetBoolean()
            || accessor.TryGetProperty(SPARSE, out _) || _views[view].TryGetProperty(STRIDE, out _))
            throw new InvalidDataException("Unsupported packed GLB accessor.");

        return bytes;
    }

    public int[] Indices(JsonElement index, int count, int vertices)
    {
        var indices = _accessors[index.GetInt32()].GetProperty(COMPONENT).GetInt32() == UNSIGNED_SHORT
            ? Array.ConvertAll(Read<ushort>(index, SCALAR, UNSIGNED_SHORT, count), value => (int)value)
            : Read<int>(index, SCALAR, UINT, count);
        if (indices.Any(value => (uint)value >= (uint)vertices))
            throw new InvalidDataException("GLB vertex index out of range.");

        return indices;
    }

    public static T Packed<T>(JsonElement value) where T : unmanaged
    {
        var values = value.EnumerateArray().Select(item => item.GetSingle()).ToArray();
        if (values.Length != Unsafe.SizeOf<T>() / WORD || !values.All(float.IsFinite))
            throw new InvalidDataException("Invalid packed float field.");

        return MemoryMarshal.Cast<float, T>(values)[START];
    }
}
