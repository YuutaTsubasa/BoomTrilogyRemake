using System.Buffers.Binary;
using System.Text.Json;

namespace Boom.Remake.Assets;

internal static class ConvertedGlb
{
    private const int START = 0, SINGLE_BUFFER = 1, WORD = sizeof(int);
    private const int HEADER = 20, CHUNK_HEADER = 8, TOTAL_AT = 8, JSON_LENGTH_AT = 12, JSON_TAG_AT = 16;
    private const int MAGIC = 0x46546C67, VERSION = 2, JSON = 0x4E4F534A, BIN = 0x004E4942;
    private const string BUFFERS = "buffers", VIEWS = "bufferViews", ACCESSORS = "accessors", URI = "uri";
    private const string BUFFER = "buffer", LENGTH = "byteLength", OFFSET = "byteOffset";
    private static readonly string FORMAT = RecipeEnum<AssetFormat>.Name(AssetFormat.Glb);
    private static readonly Type[] COPY_ERRORS = [typeof(InvalidDataException), typeof(EndOfStreamException), typeof(JsonException),
        typeof(InvalidOperationException), typeof(KeyNotFoundException), typeof(FormatException)];
    private static readonly Type[] READ_ERRORS = [typeof(InvalidDataException), typeof(JsonException), typeof(KeyNotFoundException),
        typeof(InvalidOperationException), typeof(IndexOutOfRangeException), typeof(ArgumentException), typeof(OverflowException), typeof(FormatException)];

    public static bool Matches(string id, string format) => format == FORMAT && AssetLink.IsReserved(id);

    public static int CopyMetadata(string id, Stream input, long total, Stream output)
    {
        try
        {
            Span<byte> header = stackalloc byte[HEADER];
            input.ReadExactly(header);
            var jsonLength = _JsonLength(header, total);
            var json = new byte[jsonLength];
            input.ReadExactly(json);
            Span<byte> chunk = stackalloc byte[CHUNK_HEADER];
            input.ReadExactly(chunk);
            var binLength = _BinLength(chunk, total - HEADER - jsonLength - CHUNK_HEADER);
            using var document = JsonDocument.Parse(json);
            _ValidateViews(document.RootElement, binLength);
            output.Write(header);
            output.Write(json);
            output.Write(chunk);
            return binLength;
        }
        catch (Exception error) when (COPY_ERRORS.Any(type => type.IsInstanceOfType(error)))
        {
            throw new InvalidDataException($"Invalid GLB {id}: {error.Message}", error);
        }
    }

    public static T Read<T>(string id, ReadOnlyMemory<byte> bytes, Func<JsonElement, ReadOnlyMemory<byte>, T> decode)
    {
        try
        {
            var jsonLength = _JsonLength(bytes.Span[..HEADER], bytes.Length);
            var end = HEADER + jsonLength;
            var binary = bytes[(end + CHUNK_HEADER)..];
            var chunkLength = _BinLength(bytes.Span[end..], binary.Length);
            using var document = JsonDocument.Parse(bytes.Slice(HEADER, jsonLength));
            var length = _ValidateViews(document.RootElement, chunkLength);
            return decode(document.RootElement, binary[..length]);
        }
        catch (Exception error) when (READ_ERRORS.Any(type => type.IsInstanceOfType(error)))
        {
            throw new InvalidDataException($"Invalid GLB {id}: {error.Message}", error);
        }
    }

    private static int _JsonLength(ReadOnlySpan<byte> header, long total)
    {
        var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(header[JSON_LENGTH_AT..]);
        if (!_Header(header, total) || jsonLength < START || jsonLength % WORD != START || jsonLength > total - HEADER - CHUNK_HEADER)
            throw new InvalidDataException("Invalid GLB header or JSON chunk length.");

        return jsonLength;
    }

    private static bool _Header(ReadOnlySpan<byte> header, long total) =>
        BinaryPrimitives.ReadInt32LittleEndian(header) == MAGIC && BinaryPrimitives.ReadInt32LittleEndian(header[WORD..]) == VERSION
        && BinaryPrimitives.ReadInt32LittleEndian(header[TOTAL_AT..]) == total && BinaryPrimitives.ReadInt32LittleEndian(header[JSON_TAG_AT..]) == JSON;

    private static int _BinLength(ReadOnlySpan<byte> chunk, long expected)
    {
        var binLength = BinaryPrimitives.ReadInt32LittleEndian(chunk);
        if (BinaryPrimitives.ReadInt32LittleEndian(chunk[WORD..]) != BIN || binLength != expected || binLength % WORD != START)
            throw new InvalidDataException("Invalid GLB binary chunk.");

        return binLength;
    }

    private static int _ValidateViews(JsonElement root, int chunkLength)
    {
        var buffers = root.GetProperty(BUFFERS);
        if (buffers.GetArrayLength() != SINGLE_BUFFER || buffers[START].TryGetProperty(URI, out _))
            throw new InvalidDataException("Expected one embedded GLB buffer.");

        var length = buffers[START].GetProperty(LENGTH).GetInt32();
        if (length < START || length > chunkLength || chunkLength - length >= WORD)
            throw new InvalidDataException("GLB buffer length does not match its binary chunk.");

        _ = root.GetProperty(ACCESSORS).GetArrayLength();
        if (root.GetProperty(VIEWS).Items().Any(view => !_TryRange(view, length, out _)))
            throw new InvalidDataException("GLB buffer view exceeds its embedded buffer.");

        return length;
    }

    internal static Range ViewRange(JsonElement view, int length) => _TryRange(view, length, out var range)
        ? range : throw new InvalidDataException("GLB buffer view exceeds its embedded buffer.");

    private static bool _TryRange(JsonElement view, int length, out Range range)
    {
        var offset = view.TryGetProperty(OFFSET, out var field) ? field.GetInt32() : START;
        var size = view.GetProperty(LENGTH).GetInt32();
        var valid = view.GetProperty(BUFFER).GetInt32() == START && offset >= START && size >= START && offset <= length - size;
        range = valid ? offset..(offset + size) : default;
        return valid;
    }
}
