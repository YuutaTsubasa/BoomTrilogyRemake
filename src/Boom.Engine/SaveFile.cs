using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Boom.Remake.IO;

namespace Boom.Remake.Engine;

public sealed class SaveFile<T> where T : class
{
    private readonly record struct Envelope(int Version, T State);
    private const int VERSION = 1;
    private const string VERSION_PROPERTY = "Version", STATE_PROPERTY = "State";
    private const string REFLECTION_MESSAGE = "Pass a JsonTypeInfo<T> for NativeAOT-compatible save serialization.";
    private static readonly JsonSerializerOptions OPTIONS = new() { IncludeFields = true };
    private readonly Func<Stream, T> _read;
    private readonly Action<Stream, T> _write;

    public string Path { get; }

    [RequiresUnreferencedCode(REFLECTION_MESSAGE)]
    [RequiresDynamicCode(REFLECTION_MESSAGE)]
    public SaveFile(string path)
    {
        Path = System.IO.Path.GetFullPath(path);
        _read = _ReadReflection;
        _write = _WriteReflection;
    }

    public SaveFile(string path, JsonTypeInfo<T> typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);
        Path = System.IO.Path.GetFullPath(path);
        _read = stream => _ReadTyped(stream, typeInfo);
        _write = (stream, state) => _WriteTyped(stream, state, typeInfo);
    }

    public T? Read() => AtomicFile.Read(Path, _read);

    internal static JsonObject? ReadObject(string path) =>
        AtomicFile.Read(System.IO.Path.GetFullPath(path), _ReadEnvelope)?[STATE_PROPERTY] as JsonObject;

    internal static TResult UpdateObject<TResult>(string path, Func<JsonObject, TResult> change)
    {
        path = System.IO.Path.GetFullPath(path);
        using var publication = AtomicFile.Publication.Acquire();
        var envelope = AtomicFile.Read(path, _ReadEnvelope) ?? _NewEnvelope();
        var state = (JsonObject)envelope[STATE_PROPERTY]!;
        var result = change(state);
        AtomicFile.Write(path, stream =>
        {
            using var writer = new Utf8JsonWriter(stream);
            envelope.WriteTo(writer);
            writer.Flush();
            stream.Flush(flushToDisk: true);
        });
        return result;
    }

    private static JsonObject _NewEnvelope() => new() { [VERSION_PROPERTY] = VERSION, [STATE_PROPERTY] = new JsonObject() };

    private static JsonObject _ReadEnvelope(Stream stream)
    {
        try
        {
            if (JsonNode.Parse(stream) is not JsonObject envelope || envelope[VERSION_PROPERTY] is not JsonValue version
                || !version.TryGetValue<int>(out var number) || number != VERSION)
                throw new InvalidDataException("Unsupported Boom save file.");

            if (envelope[STATE_PROPERTY] is not JsonObject)
                throw new InvalidDataException("Unsupported Boom save file.");

            return envelope;
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("Could not read the Boom save file.", error);
        }
    }

    public void Write(T state)
    {
        ArgumentNullException.ThrowIfNull(state);
        AtomicFile.Write(Path, stream =>
        {
            _write(stream, state);
            stream.Flush(flushToDisk: true);
        });
    }

    [RequiresUnreferencedCode(REFLECTION_MESSAGE)]
    [RequiresDynamicCode(REFLECTION_MESSAGE)]
    private static T _ReadReflection(Stream stream)
    {
        Envelope? save;
        try { save = JsonSerializer.Deserialize<Envelope?>(stream, OPTIONS); }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Could not read the Boom save file.", ex);
        }

        if (save is not { Version: VERSION, State: not null })
            throw new InvalidDataException("Unsupported Boom save file.");

        return save.Value.State;
    }

    [RequiresUnreferencedCode(REFLECTION_MESSAGE)]
    [RequiresDynamicCode(REFLECTION_MESSAGE)]
    private static void _WriteReflection(Stream stream, T state) =>
        JsonSerializer.Serialize(stream, new Envelope(VERSION, state), OPTIONS);

    private static T _ReadTyped(Stream stream, JsonTypeInfo<T> typeInfo)
    {
        try
        {
            using var document = JsonDocument.Parse(stream);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(VERSION_PROPERTY, out var versionElement)
                || versionElement.ValueKind != JsonValueKind.Number
                || !versionElement.TryGetInt32(out var version)
                || version != VERSION
                || !root.TryGetProperty(STATE_PROPERTY, out var stateElement)
                || stateElement.ValueKind == JsonValueKind.Null)
                throw new InvalidDataException("Unsupported Boom save file.");

            return stateElement.Deserialize(typeInfo)
                ?? throw new InvalidDataException("Unsupported Boom save file.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Could not read the Boom save file.", ex);
        }
    }

    private static void _WriteTyped(Stream stream, T state, JsonTypeInfo<T> typeInfo)
    {
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        writer.WriteNumber(VERSION_PROPERTY, VERSION);
        writer.WritePropertyName(STATE_PROPERTY);
        JsonSerializer.Serialize(writer, state, typeInfo);
        writer.WriteEndObject();
        writer.Flush();
    }
}
