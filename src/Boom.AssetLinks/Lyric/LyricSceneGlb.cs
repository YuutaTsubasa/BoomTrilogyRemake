using System.Numerics;
using System.Xml.Linq;

namespace Boom.Remake.Assets.Lyric;

internal sealed class LyricSceneGlb
{
    private const string VEC2 = "VEC2", VEC3 = "VEC3", SCALAR = "SCALAR", POSITION = "POSITION", NORMAL = "NORMAL", UV = "TEXCOORD_0";
    private const int EMPTY = 0, VERTEX_BUFFER = 34962, INDEX_BUFFER = 34963, FLOAT = 5126, SHORT = 5123, UINT = 5125;
    private readonly GlbBuffers _buffers;
    private readonly Func<string, ReadOnlyMemory<byte>?> _readModel;
    private readonly Func<string, XElement?> _readMaterial;
    private readonly Func<string, ReadOnlyMemory<byte>?> _readTexture;
    private readonly Action<string>? _missing;
    private readonly Dictionary<string, int?> _meshIds = new(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<GlbBuffers.Accessor> Accessors => _buffers.Accessors;
    public IReadOnlyList<GlbBuffers.BufferView> Views => _buffers.Views;
    public List<object> Meshes { get; } = [];
    public BindRigMaterials Materials { get; }

    public LyricSceneGlb(string level, MemoryStream binary, Func<string, ReadOnlyMemory<byte>?> readModel, Func<string, XElement?> readMaterial,
        Func<string, ReadOnlyMemory<byte>?> readTexture, Action<string>? missing)
    {
        _buffers = new GlbBuffers(binary);
        _readModel = readModel;
        _readMaterial = readMaterial;
        _readTexture = readTexture;
        _missing = missing;
        Materials = new BindRigMaterials(level, bytes => _buffers.View(bytes.Span, null), null);
    }

    public int? Mesh(string path)
    {
        if (_meshIds.TryGetValue(path, out var known))
            return known;

        var model = _readModel(path);
        if (model == null)
            _missing?.Invoke(path);
        var parts = model is {} bytes ? _Parts(path, bytes) : [];
        var vectors = new Dictionary<Vector3[], int>();
        var uvs = new Dictionary<Vector2[], int>();
        int? id = parts.Length == EMPTY ? null : Meshes.Count;
        if (id != null)
            Meshes.Add(new { name = path, primitives = parts.Select(part => _Primitive(path, part, vectors, uvs)).ToArray() });
        _meshIds.Add(path, id);
        return id;
    }

    internal static float[] Components(Vector3 v) => [v.X, v.Y, v.Z];

    internal static float[] Components(Matrix4x4 v) => [v.M11, v.M12, v.M13, v.M14, v.M21, v.M22, v.M23, v.M24,
        v.M31, v.M32, v.M33, v.M34, v.M41, v.M42, v.M43, v.M44];

    private object _Primitive(string path, CryPart part, Dictionary<Vector3[], int> vectors, Dictionary<Vector2[], int> uvs)
    {
        var material = Materials.Add(part, path);
        if (!vectors.TryGetValue(part.Vertices, out var position))
            vectors.Add(part.Vertices, position = _buffers.Field(part.Vertices, VEC3, FLOAT, VERTEX_BUFFER,
                min: Components(part.Vertices.Aggregate(Vector3.Min)), max: Components(part.Vertices.Aggregate(Vector3.Max))));
        if (!uvs.TryGetValue(part.Uv, out var uv))
            uvs.Add(part.Uv, uv = _buffers.Field(part.Uv, VEC2, FLOAT, VERTEX_BUFFER));
        if (!vectors.TryGetValue(part.Normals, out var normal))
            vectors.Add(part.Normals, normal = _buffers.Field(part.Normals, VEC3, FLOAT, VERTEX_BUFFER));
        var attributes = new Dictionary<string, int> { [POSITION] = position, [UV] = uv, [NORMAL] = normal };
        var indices = part.Vertices.Length <= ushort.MaxValue
            ? _buffers.Field(Array.ConvertAll(part.Indices, i => checked((ushort)i)), SCALAR, SHORT, INDEX_BUFFER)
            : _buffers.Field(part.Indices, SCALAR, UINT, INDEX_BUFFER);
        return new { attributes, indices, material };
    }

    private CryPart[] _Parts(string path, ReadOnlyMemory<byte> model)
    {
        var slots = new CryMaterialSlots(path, _readMaterial, _readTexture, _missing);
        return CryVisibleMesh.Read(model).Where(part => part.Indices.Length > EMPTY).Select(slots.Resolve).OfType<CryPart>().ToArray();
    }
}
