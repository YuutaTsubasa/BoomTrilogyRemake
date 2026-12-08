using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Boom.Remake.IO;

namespace Boom.Remake.Assets;

public readonly record struct HandheldGeometry(uint Id, uint Mesh)
{
    private const string GEOMETRY = "GEOB", HEADER = "GEOH", LOD = "GLOD";
    private const int ID = 25, MESH = 1, WORD = sizeof(uint);

    public static HandheldGeometry? Read(HandheldCookedChunk geometry)
    {
        if (geometry.Tag != GEOMETRY)
            throw new InvalidDataException("Expected a geometry definition.");

        var children = geometry.Children().ToArray();
        var lod = children.FirstOrDefault(c => c.Tag == LOD);
        if (lod.Tag != LOD)
            return null;

        if (children.Where(c => c.Tag == HEADER).ToArray() is not [var header] || header.Payload.Length < ID + WORD || lod.Payload.Length < MESH + WORD)
            throw new InvalidDataException("Invalid handheld geometry definition.");

        return new(BinaryPrimitives.ReadUInt32LittleEndian(header.Payload.Span[ID..]), BinaryPrimitives.ReadUInt32LittleEndian(lod.Payload.Span[MESH..]));
    }
}

public readonly record struct HandheldGeometryInstance(string Name, uint Id, uint Definition, bool Placed, Matrix4x4 Local)
{
    private const int LIGHT_MASK = 110, MASK_BYTES = sizeof(uint);
    private const int RIGHT = 2, FORWARD = 14, POSITION = 26, SCALE = 38, FLAGS = 50, ID = 54, DEFINITION = 58, NAME = 62, NAME_BYTES = 32;
    private const int WORD = sizeof(float), ZERO = 0, PLACED_BIT = 0;
    private const float AFFINE = 1f;
    private const byte TERMINATOR = 0;

    internal static uint ReadLightMask(ReadOnlySpan<byte> data) =>
        data.Length >= LIGHT_MASK + MASK_BYTES ? BinaryPrimitives.ReadUInt32LittleEndian(data[LIGHT_MASK..]) : ZERO;

    internal static Vector3 ReadForward(ReadOnlySpan<byte> data) => _Vector(data[FORWARD..]);

    public static HandheldGeometryInstance Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < NAME + NAME_BYTES)
            throw new InvalidDataException("Incomplete handheld geometry instance.");

        var right = _Vector(data[RIGHT..]);
        var forward = ReadForward(data);
        var position = _Vector(data[POSITION..]);
        var scale = _Vector(data[SCALE..]);
        var up = Vector3.Cross(forward, right) * scale.Y;
        right *= scale.X;
        forward *= scale.Z;
        if (!_Finite(right) || !_Finite(up) || !_Finite(forward) || !_Finite(position))
            throw new InvalidDataException("Nonfinite handheld instance transform.");

        var local = new Matrix4x4(right.X, right.Y, right.Z, ZERO, up.X, up.Y, up.Z, ZERO,
            forward.X, forward.Y, forward.Z, ZERO, position.X, position.Y, position.Z, AFFINE);
        var field = data.Slice(NAME, NAME_BYTES);
        var end = field.IndexOf(TERMINATOR);
        return new(Encoding.ASCII.GetString(end < ZERO ? field : field[..end]), BinaryPrimitives.ReadUInt32LittleEndian(data[ID..]),
            BinaryPrimitives.ReadUInt32LittleEndian(data[DEFINITION..]), BitHelper.GetBit(data[FLAGS], PLACED_BIT), local);
    }

    private static bool _Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
    private static Vector3 _Vector(ReadOnlySpan<byte> data) => new(BinaryPrimitives.ReadSingleLittleEndian(data),
        BinaryPrimitives.ReadSingleLittleEndian(data[WORD..]), BinaryPrimitives.ReadSingleLittleEndian(data[(WORD + WORD)..]));
}
