using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Boom.Remake.Assets;

internal sealed class GlbData(JsonElement root, ReadOnlyMemory<byte> binary)
{
    private const string ACCESSORS = "accessors", BUFFER_VIEWS = "bufferViews", COUNT = "count";
    private const string OFFSET = "byteOffset";
    private const string VIEW = "bufferView", ACCESSOR_TYPE = "type", COMPONENT = "componentType";
    private const string SPARSE = "sparse", STRIDE = "byteStride", SCALAR = "SCALAR";
    private const string NORMALIZED = "normalized";
    public const int FLOAT = 5126, UNSIGNED_SHORT = 5123;
    private const int START = 0, UNSIGNED_BYTE = 5121, UINT = 5125, WORD = sizeof(int);
    private readonly JsonElement[] _accessors = root.GetProperty(ACCESSORS).Items();
    private readonly JsonElement[] _views = root.GetProperty(BUFFER_VIEWS).Items();
    public ReadOnlyMemory<byte> Binary { get; } = binary;
    public JsonElement Root { get; } = root;

    public static T Open<T>(string name, ReadOnlyMemory<byte> bytes, Func<GlbData, T> decode) =>
        ConvertedGlb.Read(name, bytes, (root, binary) => decode(new(root, binary)));

    public int Count(JsonElement index) => _accessors[index.GetInt32()].GetProperty(COUNT).GetInt32();

    public ReadOnlyMemory<byte> View(int index) => Binary[ConvertedGlb.ViewRange(_views[index], Binary.Length)];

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
            || !_Tight(accessor, _views[view]))
            throw new InvalidDataException("Unsupported packed GLB accessor.");

        return bytes;
    }

    private static bool _Tight(JsonElement accessor, JsonElement view) => _Plain(accessor) && !view.TryGetProperty(STRIDE, out _);

    private static bool _Plain(JsonElement accessor) =>
        (!accessor.TryGetProperty(OFFSET, out var offset) || offset.GetInt32() == START)
        && (!accessor.TryGetProperty(NORMALIZED, out var normalized) || !normalized.GetBoolean()) && !accessor.TryGetProperty(SPARSE, out _);

    public int[] Indices(JsonElement index, int count, int vertices)
    {
        var component = _accessors[index.GetInt32()].GetProperty(COMPONENT).GetInt32();
        var (indices, limit) = component switch
        {
            UNSIGNED_BYTE => (Array.ConvertAll(Read<byte>(index, SCALAR, component, count), value => (int)value), byte.MaxValue),
            UNSIGNED_SHORT => (Array.ConvertAll(Read<ushort>(index, SCALAR, component, count), value => (int)value), ushort.MaxValue),
            UINT => (Read<int>(index, SCALAR, component, count), int.MaxValue),
            _ => throw new InvalidDataException("Expected unsigned GLB vertex indices.")
        };
        var upperBound = (uint)Math.Min(vertices, limit);
        if (indices.Any(value => (uint)value >= upperBound))
            throw new InvalidDataException("GLB vertex index out of range.");

        return indices;
    }

    public static T Packed<T>(JsonElement value) where T : unmanaged
    {
        var values = value.Items().Select(item => item.GetSingle()).ToArray();
        if (values.Length != Unsafe.SizeOf<T>() / WORD || !values.All(float.IsFinite))
            throw new InvalidDataException("Invalid packed float field.");

        return MemoryMarshal.Cast<float, T>(values)[START];
    }
}
