using System.Buffers.Binary;
using System.Numerics;

namespace Boom.Remake.Assets;

internal sealed class CryPhysicsData
{
    public const int BOX = 0, MESH = 1, SPHERE = 4, CYLINDER = 5, CAPSULE = 6;
    public const int PAYLOAD = 96, VECTOR_BYTES = sizeof(float) * 3;
    private const int VERSION = 24, EXPECTED_VERSION = 1, SHAPE_KIND = 92, SURFACE_SLOT = 80, BEGIN = 0;
    private const int BYTE = sizeof(byte), WORD = sizeof(int), HALF = sizeof(ushort), COMPONENT = sizeof(float);
    private readonly ReadOnlyMemory<byte> _data;
    public int Kind => Int(SHAPE_KIND);
    public int DefaultSlot => Int(SURFACE_SLOT);
    public int Length => _data.Length;

    public CryPhysicsData(ReadOnlyMemory<byte> bytes)
    {
        _data = bytes;
        if (bytes.Length < PAYLOAD || BinaryPrimitives.ReadInt32BigEndian(bytes.Span) != bytes.Length - VERSION || Int(VERSION) != EXPECTED_VERSION)
            throw new InvalidDataException("Invalid Wii U model physics stream.");
    }

    public byte Byte(int offset) => _Span(offset, BYTE)[BEGIN];
    public int Int(int offset) => BinaryPrimitives.ReadInt32LittleEndian(_Span(offset, WORD));
    public int Short(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(_Span(offset, HALF));
    public float Float(int offset) => BinaryPrimitives.ReadSingleLittleEndian(_Span(offset, COMPONENT));
    public Vector3 Vector(int offset) => new(Float(offset), Float(offset + COMPONENT), Float(offset + COMPONENT + COMPONENT));

    private ReadOnlySpan<byte> _Span(int offset, int length) =>
        offset >= BEGIN && offset <= _data.Length - length ? _data.Span.Slice(offset, length) : throw new InvalidDataException("Truncated Wii U physics field.");
}
