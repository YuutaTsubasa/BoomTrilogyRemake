using System.Runtime.InteropServices;
using Boom.Remake.Assets.Lyric;

namespace Boom.Remake.Assets;

internal sealed class GlbBuffers(MemoryStream binary)
{
    private const int EMBEDDED_BUFFER = 0;

    public List<object> Accessors { get; } = [];
    public List<object> Views { get; } = [];

    public int Field<T>(T[] data, string type, int componentType, int? target = null, int? items = null,
        float[]? min = null, float[]? max = null) where T : unmanaged
    {
        var bufferView = View(MemoryMarshal.AsBytes(data.AsSpan()), target);
        var index = Accessors.Count;
        Accessors.Add(new { bufferView, componentType, count = items ?? data.Length, type, min, max });
        return index;
    }

    public int View(ReadOnlySpan<byte> bytes, int? target)
    {
        GlbContainer.Align(binary);
        var index = Views.Count;
        Views.Add(new { buffer = EMBEDDED_BUFFER, byteOffset = binary.Length, byteLength = bytes.Length, target });
        binary.Write(bytes);
        return index;
    }
}
