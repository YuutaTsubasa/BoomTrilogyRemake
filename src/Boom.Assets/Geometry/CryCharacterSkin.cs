using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace Boom.Remake.Assets;

public readonly record struct CryCharacterSkin(Bone[] Bones, VertexSkin[] Vertices)
{
    public const uint BONE_DESCRIPTORS = 0xacdc0000, INTERNAL_VERTICES = 0xacdc0005, EXTERNAL_VERTEX_MAP = 0xacdc0006;
    private const int PREFIX = 32, BONE_BYTES = 584, BIND = 264, NAME = 312, NAME_BYTES = 256, PARENT = 572;
    private const int VERTEX_BYTES = 64, JOINTS = 36, WEIGHTS = 44, WORD = sizeof(float), HALF = sizeof(ushort);
    private const int ZERO = 0, FIRST = 0, Y = 1, Z = 2, W = 3, COLUMNS = 4, ROOT = -1;
    private const float UNIT = 1f, WEIGHT_TOLERANCE = 0.01f;
    private const byte TERMINATOR = 0;

    public static CryCharacterSkin Read(ReadOnlyMemory<byte> descriptors, ReadOnlyMemory<byte> vertices, ReadOnlyMemory<byte> map)
    {
        if (descriptors.Length <= PREFIX || (descriptors.Length - PREFIX) % BONE_BYTES != ZERO || vertices.Length < PREFIX
            || (vertices.Length - PREFIX) % VERTEX_BYTES != ZERO || map.Length % HALF != ZERO)
            throw new InvalidDataException("Invalid Wii U character skin chunk sizes.");

        var bones = new Bone[(descriptors.Length - PREFIX) / BONE_BYTES];
        var ids = new HashSet<uint>();
        Enumerable.Range(FIRST, bones.Length).Aggregate(bones, (result, index) =>
        {
            var record = descriptors.Span.Slice(PREFIX + index * BONE_BYTES, BONE_BYTES);
            var world = _Bind(record[BIND..]);
            var offset = BinaryPrimitives.ReadInt32BigEndian(record[PARENT..]);
            var id = BinaryPrimitives.ReadUInt32BigEndian(record);
            if (offset > ZERO || offset < -index || !ids.Add(id) || !Matrix4x4.Invert(world, out var inverse)
                || !float.IsFinite(inverse.GetDeterminant()))
                throw new InvalidDataException("Invalid Wii U character bind hierarchy.");

            var parent = offset == ZERO ? ROOT : index + offset;
            var field = record.Slice(NAME, NAME_BYTES);
            var end = field.IndexOf(TERMINATOR);
            var name = Encoding.UTF8.GetString(end == ROOT ? field : field[..end]);
            result[index] = new(id, name, parent, parent == ROOT ? world : world * result[parent].InverseBind, inverse);
            return result;
        });

        var weights = Enumerable.Range(FIRST, (vertices.Length - PREFIX) / VERTEX_BYTES).Select(index => _Skin(vertices, index, bones.Length)).ToArray();
        var ordered = Enumerable.Range(FIRST, map.Length / HALF).Select(index =>
        {
            var vertex = BinaryPrimitives.ReadUInt16BigEndian(map.Span[(index * HALF)..]);
            return vertex < weights.Length ? weights[vertex] : throw new InvalidDataException("Invalid Wii U character vertex map.");
        }).ToArray();
        return new(bones, ordered);
    }

    private static VertexSkin _Skin(ReadOnlyMemory<byte> vertices, int index, int boneCount)
    {
        var start = PREFIX + index * VERTEX_BYTES;
        int Joint(int component) => BinaryPrimitives.ReadUInt16BigEndian(vertices.Span[(start + JOINTS + component * HALF)..]);
        float Weight(int component) => BinaryPrimitives.ReadSingleBigEndian(vertices.Span[(start + WEIGHTS + component * WORD)..]);
        var skin = new VertexSkin(Joint(FIRST), Joint(Y), Joint(Z), Joint(W), new(Weight(FIRST), Weight(Y), Weight(Z), Weight(W)));
        if (skin.A >= boneCount || skin.B >= boneCount || skin.C >= boneCount || skin.D >= boneCount
            || Vector4.Min(skin.Weights, Vector4.Zero) != Vector4.Zero || !(MathF.Abs(Vector4.Dot(skin.Weights, Vector4.One) - UNIT) <= WEIGHT_TOLERANCE))
            throw new InvalidDataException("Invalid Wii U character skin weights.");

        return skin;
    }

    private static Matrix4x4 _Bind(ReadOnlySpan<byte> record)
    {
        var columnX = _Field(record, FIRST);
        var columnY = _Field(record, Y);
        var columnZ = _Field(record, Z);
        var position = _Field(record, W);
        return new(columnX.X, columnX.Y, columnX.Z, ZERO, columnY.X, columnY.Y, columnY.Z, ZERO,
            columnZ.X, columnZ.Y, columnZ.Z, ZERO, position.X, position.Y, position.Z, UNIT);
    }

    private static Vector3 _Field(ReadOnlySpan<byte> record, int column) => new(
        BinaryPrimitives.ReadSingleBigEndian(record[(column * WORD)..]),
        BinaryPrimitives.ReadSingleBigEndian(record[((COLUMNS + column) * WORD)..]),
        BinaryPrimitives.ReadSingleBigEndian(record[((COLUMNS * Z + column) * WORD)..]));
}
