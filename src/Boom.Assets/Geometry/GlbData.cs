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

    public static void CopyValidated(string name, Stream input, int totalLength, Stream output)
    {
        try { _CopyValidated(name, input, totalLength, output); }
        catch (Exception error) when (error is InvalidDataException or EndOfStreamException)
        { throw new InvalidDataException($"Invalid GLB {name}: {error.Message}", error); }
    }

    public static T Open<T>(string name, ReadOnlyMemory<byte> bytes, Func<GlbData, T> decode)
    {
        var jsonLength = _JsonLength(name, bytes.Span, bytes.Length);
        var end = HEADER + jsonLength;
        var chunkLength = _ChunkLength(name, bytes.Span[end..], bytes.Length - end - CHUNK_HEADER);
        return _WithDocument(name, bytes.Slice(HEADER, jsonLength), chunkLength,
            (root, length) => decode(new(root, bytes.Slice(end + CHUNK_HEADER, length))));
    }

    private static void _CopyValidated(string name, Stream input, int totalLength, Stream output)
    {
        Span<byte> header = stackalloc byte[HEADER];
        input.ReadExactly(header);
        var json = new byte[_JsonLength(name, header, totalLength)];
        input.ReadExactly(json);
        Span<byte> chunk = stackalloc byte[CHUNK_HEADER];
        input.ReadExactly(chunk);
        var chunkLength = _ChunkLength(name, chunk, totalLength - HEADER - json.Length - CHUNK_HEADER);
        _WithDocument(name, json, chunkLength, (root, length) =>
        {
            _ = root.GetProperty(ACCESSORS).GetArrayLength();
            Array.ForEach(root.GetProperty(BUFFER_VIEWS).EnumerateArray().ToArray(), view => _ViewRange(view, length));
            return true;
        });
        output.Write(header);
        output.Write(json);
        output.Write(chunk);
        const int COPY_BYTES = 64 * 1024;
        var buffer = new byte[Math.Min(COPY_BYTES, chunkLength)];
        void CopyBlock(int size)
        {
            var block = buffer.AsSpan(START, size);
            input.ReadExactly(block);
            output.Write(block);
        }
        Enumerable.Range(START, chunkLength / COPY_BYTES).ToList().ForEach(_ => CopyBlock(COPY_BYTES));
        CopyBlock(chunkLength % COPY_BYTES);
        if (input.ReadByte() >= START)
            throw new InvalidDataException("Trailing GLB data: " + name);
    }

    private static int _JsonLength(string name, ReadOnlySpan<byte> header, int total)
    {
        if (total < HEADER + CHUNK_HEADER || BinaryPrimitives.ReadInt32LittleEndian(header) != MAGIC
            || BinaryPrimitives.ReadInt32LittleEndian(header[WORD..]) != VERSION
            || BinaryPrimitives.ReadInt32LittleEndian(header[TOTAL_LENGTH_AT..]) != total
            || BinaryPrimitives.ReadInt32LittleEndian(header[JSON_TAG_AT..]) != JSON)
            throw new InvalidDataException("Invalid GLB header: " + name);

        var length = BinaryPrimitives.ReadInt32LittleEndian(header[JSON_LENGTH_AT..]);
        return length >= START && length <= total - HEADER - CHUNK_HEADER ? length : throw new InvalidDataException("Invalid GLB JSON length: " + name);
    }

    private static int _ChunkLength(string name, ReadOnlySpan<byte> chunk, int expected) =>
        BinaryPrimitives.ReadInt32LittleEndian(chunk[WORD..]) == BIN && BinaryPrimitives.ReadInt32LittleEndian(chunk) == expected
            ? expected : throw new InvalidDataException("Invalid GLB binary chunk: " + name);

    private static T _WithDocument<T>(string name, ReadOnlyMemory<byte> json, int chunkLength, Func<JsonElement, int, T> decode)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var buffers = document.RootElement.GetProperty(BUFFERS);
            if (buffers.GetArrayLength() != EMBEDDED_BUFFERS || buffers[START].TryGetProperty(URI, out _))
                throw new InvalidDataException("Expected one embedded GLB buffer.");

            var length = buffers[START].GetProperty(LENGTH_BYTES).GetInt32();
            if (length < START || length > chunkLength || chunkLength - length >= WORD)
                throw new InvalidDataException("GLB buffer length does not match its chunk.");

            return decode(document.RootElement, length);
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException
            or IndexOutOfRangeException or ArgumentException or OverflowException or FormatException)
        {
            throw new InvalidDataException("Invalid GLB data: " + name, error);
        }
    }

    public int Count(JsonElement index) => _accessors[index.GetInt32()].GetProperty(COUNT).GetInt32();

    public ReadOnlyMemory<byte> View(int index) => Binary[_ViewRange(_views[index], Binary.Length)];

    private static Range _ViewRange(JsonElement view, int bufferLength)
    {
        if (view.GetProperty(BUFFER).GetInt32() != START)
            throw new InvalidDataException("Expected an embedded GLB buffer.");

        var offset = view.TryGetProperty(OFFSET, out var value) ? value.GetInt32() : START;
        var length = view.GetProperty(LENGTH_BYTES).GetInt32();
        if (offset < START || length < START || offset > bufferLength - length)
            throw new InvalidDataException("GLB buffer view exceeds its embedded buffer.");

        return offset..(offset + length);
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
