using System.Buffers.Binary;
using System.Numerics;

namespace Boom.Remake.Assets;

public readonly record struct HandheldMesh(uint Id, HandheldMeshPart[] Parts)
{
    private const string MESH = "MESH", INFO = "MSHH", SUBMESH = "SMSH";
    private const int ID = 17, WORD = sizeof(uint);

    public static HandheldMesh Read(HandheldCookedChunk chunk)
    {
        var children = _Children(chunk).ToArray();
        return new(_ReadId(children), children.Where(c => c.Tag == SUBMESH).Select(HandheldMeshPart.Read).ToArray());
    }

    internal static uint ReadId(HandheldCookedChunk chunk) => _ReadId(_Children(chunk));

    private static IEnumerable<HandheldCookedChunk> _Children(HandheldCookedChunk chunk)
    {
        if (chunk.Tag != MESH)
            throw new InvalidDataException("Expected a handheld mesh.");

        return chunk.Children();
    }

    private static uint _ReadId(IEnumerable<HandheldCookedChunk> children)
    {
        var info = children.Where(c => c.Tag == INFO).ToArray();
        if (info is not [var header] || header.Payload.Length < ID + WORD)
            throw new InvalidDataException("Missing or incomplete handheld mesh header.");

        return BinaryPrimitives.ReadUInt32LittleEndian(header.Payload.Span[ID..]);
    }
}

public readonly record struct HandheldMeshPart(uint Material, HandheldVertex[] Vertices, ushort[] Indices)
{
    private const string INFO = "MHDR", VERTICES = "MVTX", INDICES = "MIDX";
    private const int VERTEX_COUNT = 1, INDEX_COUNT = 3, MATERIAL = 6, SCALE = 14, COLOR = 12, UV = 16, NORMAL = 24;
    private const int WORD = sizeof(float), INDEX_BYTES = sizeof(ushort), VECTOR_BYTES = WORD * 3, STRIDE = NORMAL + VECTOR_BYTES;
    private const int ZERO = 0, GREEN = 1, BLUE = 2, ALPHA = 3;

    internal static HandheldMeshPart Read(HandheldCookedChunk chunk)
    {
        var children = chunk.Children().ToLookup(c => c.Tag);
        var info = _Section(INFO).Span;
        var values = _Section(VERTICES);
        var triangles = _Section(INDICES);
        if (info.Length < SCALE + WORD)
            throw new InvalidDataException("Truncated handheld mesh primitive header.");

        var count = BinaryPrimitives.ReadUInt16LittleEndian(info[VERTEX_COUNT..]);
        var length = BinaryPrimitives.ReadUInt16LittleEndian(info[INDEX_COUNT..]);
        var material = BinaryPrimitives.ReadUInt32LittleEndian(info[MATERIAL..]);
        var scale = BinaryPrimitives.ReadSingleLittleEndian(info[SCALE..]);
        var stride = count == ZERO ? ZERO : values.Length / count;
        if (count != ZERO && stride < STRIDE || stride * count != values.Length || length * INDEX_BYTES > triangles.Length || !float.IsFinite(scale))
            throw new InvalidDataException("Invalid handheld mesh primitive buffers.");

        var vertices = Enumerable.Range(ZERO, count).Select(i =>
        {
            var bytes = values.Span[(i * stride)..];
            var position = _Vector(bytes) * scale;
            var normal = _Vector(bytes[NORMAL..]);
            var uv = new Vector2(BinaryPrimitives.ReadSingleLittleEndian(bytes[UV..]), BinaryPrimitives.ReadSingleLittleEndian(bytes[(UV + WORD)..]));
            var color = new Vector4(bytes[COLOR], bytes[COLOR + GREEN], bytes[COLOR + BLUE], bytes[COLOR + ALPHA]) / byte.MaxValue;
            if (!float.IsFinite(position.LengthSquared()) || !float.IsFinite(uv.X) || !float.IsFinite(uv.Y))
                throw new InvalidDataException("Nonfinite handheld mesh vertex.");

            return new HandheldVertex(position, _Normal(normal), uv, color);
        }).ToArray();
        var indices = Enumerable.Range(ZERO, length).Select(i => BinaryPrimitives.ReadUInt16LittleEndian(triangles.Span[(i * INDEX_BYTES)..])).ToArray();
        if (indices.Any(index => index >= count))
            throw new InvalidDataException("Handheld mesh index exceeds the primitive's vertex count.");

        return new(material, vertices, indices);

        ReadOnlyMemory<byte> _Section(string tag) => children[tag].ToArray() is [var part] ? part.Payload
            : throw new InvalidDataException($"Expected one {tag} section in the handheld mesh primitive.");
    }

    private static Vector3 _Normal(Vector3 normal)
    {
        if (float.IsNaN(normal.X) && float.IsNaN(normal.Y) && float.IsNaN(normal.Z))
            return Vector3.UnitY;

        var length = normal.LengthSquared();
        if (!float.IsFinite(length))
            throw new InvalidDataException("Nonfinite handheld mesh vertex.");

        return length > ZERO ? Vector3.Normalize(normal) : Vector3.UnitY;
    }

    private static Vector3 _Vector(ReadOnlySpan<byte> bytes) => new(BinaryPrimitives.ReadSingleLittleEndian(bytes),
        BinaryPrimitives.ReadSingleLittleEndian(bytes[WORD..]), BinaryPrimitives.ReadSingleLittleEndian(bytes[(WORD + WORD)..]));
}

public readonly record struct HandheldVertex(Vector3 Position, Vector3 Normal, Vector2 TexCoord, Vector4 Color);
