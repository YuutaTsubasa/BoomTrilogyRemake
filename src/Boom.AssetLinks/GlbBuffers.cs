using System.Runtime.InteropServices;
using System.Text.Json.Serialization;
using Boom.Remake.Assets.Lyric;

namespace Boom.Remake.Assets;

internal sealed class GlbBuffers(MemoryStream binary)
{
    internal readonly record struct Accessor(
        [property: JsonPropertyName("bufferView")] int BufferView,
        [property: JsonPropertyName("componentType")] int ComponentType,
        [property: JsonPropertyName("count")] int Count,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("min")] float[]? Min,
        [property: JsonPropertyName("max")] float[]? Max);

    internal readonly record struct BufferView(
        [property: JsonPropertyName("buffer")] int Buffer,
        [property: JsonPropertyName("byteOffset")] long ByteOffset,
        [property: JsonPropertyName("byteLength")] int ByteLength,
        [property: JsonPropertyName("target")] int? Target);

    private const int EMBEDDED_BUFFER = 0;
    private readonly List<Accessor> _accessors = [];
    private readonly List<BufferView> _views = [];

    public IReadOnlyList<Accessor> Accessors => _accessors;
    public IReadOnlyList<BufferView> Views => _views;

    public int Field<T>(T[] data, string type, int componentType, int? target = null, int? items = null,
        float[]? min = null, float[]? max = null) where T : unmanaged
    {
        var bufferView = View(MemoryMarshal.AsBytes(data.AsSpan()), target);
        var index = _accessors.Count;
        _accessors.Add(new(bufferView, componentType, items ?? data.Length, type, min, max));
        return index;
    }

    public int View(ReadOnlySpan<byte> bytes, int? target)
    {
        GlbContainer.Align(binary);
        var index = _views.Count;
        _views.Add(new(EMBEDDED_BUFFER, binary.Length, bytes.Length, target));
        binary.Write(bytes);
        return index;
    }
}
