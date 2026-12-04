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

    public static bool Matches(string id, string format) => format == FORMAT && AssetLink.IsReserved(id);

    public static int CopyMetadata(string id, Stream input, long total, Stream output)
    {
        try
        {
            Span<byte> header = stackalloc byte[HEADER];
            input.ReadExactly(header);
            var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(header[JSON_LENGTH_AT..]);
            if (BinaryPrimitives.ReadInt32LittleEndian(header) != MAGIC || BinaryPrimitives.ReadInt32LittleEndian(header[WORD..]) != VERSION
                || BinaryPrimitives.ReadInt32LittleEndian(header[TOTAL_AT..]) != total || BinaryPrimitives.ReadInt32LittleEndian(header[JSON_TAG_AT..]) != JSON
                || jsonLength < START || jsonLength % WORD != START || jsonLength > total - HEADER - CHUNK_HEADER)
                throw new InvalidDataException("Invalid GLB header or JSON chunk length.");

            var json = new byte[jsonLength];
            input.ReadExactly(json);
            Span<byte> chunk = stackalloc byte[CHUNK_HEADER];
            input.ReadExactly(chunk);
            var binLength = BinaryPrimitives.ReadInt32LittleEndian(chunk);
            if (BinaryPrimitives.ReadInt32LittleEndian(chunk[WORD..]) != BIN || binLength != total - HEADER - jsonLength - CHUNK_HEADER || binLength % WORD != START)
                throw new InvalidDataException("Invalid GLB binary chunk.");

            using var document = JsonDocument.Parse(json);
            _ValidateViews(document.RootElement, binLength);
            output.Write(header);
            output.Write(json);
            output.Write(chunk);
            return binLength;
        }
        catch (Exception error) when (error is InvalidDataException or EndOfStreamException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new InvalidDataException($"Invalid GLB {id}: {error.Message}", error);
        }
    }

    private static void _ValidateViews(JsonElement root, int chunkLength)
    {
        var buffers = root.GetProperty(BUFFERS);
        if (buffers.GetArrayLength() != SINGLE_BUFFER || buffers[START].TryGetProperty(URI, out _))
            throw new InvalidDataException("Expected one embedded GLB buffer.");

        var length = buffers[START].GetProperty(LENGTH).GetInt32();
        if (length < START || length > chunkLength || chunkLength - length >= WORD)
            throw new InvalidDataException("GLB buffer length does not match its binary chunk.");

        _ = root.GetProperty(ACCESSORS).GetArrayLength();
        if (root.GetProperty(VIEWS).EnumerateArray().Any(view =>
        {
            var offset = view.TryGetProperty(OFFSET, out var field) ? field.GetInt32() : START;
            var size = view.GetProperty(LENGTH).GetInt32();
            return view.GetProperty(BUFFER).GetInt32() != START || offset < START || size < START || offset > length - size;
        }))
            throw new InvalidDataException("GLB buffer view exceeds its embedded buffer.");
    }
}
