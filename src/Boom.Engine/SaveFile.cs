using System.Text.Json;
using Boom.Remake.IO;

namespace Boom.Remake.Engine;

public sealed class SaveFile<T>(string path) where T : class
{
    private readonly record struct Envelope(int Version, T State);
    private const int VERSION = 1;
    private static readonly JsonSerializerOptions OPTIONS = new() { IncludeFields = true };

    public string Path { get; } = System.IO.Path.GetFullPath(path);

    public T? Read() => AtomicFile.Read(Path, stream =>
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
    });

    public void Write(T state)
    {
        ArgumentNullException.ThrowIfNull(state);
        AtomicFile.Write(Path, stream =>
        {
            JsonSerializer.Serialize(stream, new Envelope(VERSION, state), OPTIONS);
            stream.Flush(flushToDisk: true);
        });
    }
}
