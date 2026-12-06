using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Assets;

internal sealed class CryTerrainOctree(string[] models, string[] plants, ImmutableArray<Brush>.Builder brushes)
{
    private const int FIRST = 0, SINGLE_ROOT = 1, NODE_VERSION = 4, NODE_BYTES = 32, CHILD_MASK = 2, BLOCK_SIZE = 28;
    private const int BOX_MIN = 4, BOX_MAX = 16, MODEL = 36, MATRIX = 44, LAYER = 28, WORD = sizeof(float);
    private const int BRUSH = 1, BRUSH_BYTES = 104, DECAL = 7, DECAL_BYTES = 120, PLANT = 2, PLANT_BYTES = 64, VOLUME = 22, VOLUME_BYTES = 96;
    private const int PLANT_SCALE = 56, ANGLE_Z = 61, ANGLE_X = 62, ANGLE_Y = 63, Y = 1, Z = 2, W = 3, ROW = 4, THIRD_ROW = 8;
    private const float AFFINE_W = 1f, BASIS_W = 0f, BYTE_TO_RADIANS = MathF.Tau / 256f;

    public int Read(ReadOnlyMemory<byte> bytes, int start, int limit)
    {
        var cursor = start;
        var pending = SINGLE_ROOT;
        var complete = Enumerable.Range(FIRST, (limit - start) / NODE_BYTES).Any(_ =>
        {
            if (limit - cursor < NODE_BYTES || BinaryPrimitives.ReadUInt16LittleEndian(bytes.Span[cursor..]) != NODE_VERSION)
                throw new InvalidDataException("Invalid Wii U terrain octree node.");

            var children = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Span[(cursor + CHILD_MASK)..]);
            var size = _Int(bytes, cursor + BLOCK_SIZE);
            cursor += NODE_BYTES;
            if (size < FIRST || size > limit - cursor)
                throw new InvalidDataException("Truncated terrain object block.");

            var end = cursor + size;
            if (size > FIRST && !Enumerable.Range(FIRST, size / PLANT_BYTES).Any(_ =>
                {
                    cursor = _Object(bytes, cursor, end);
                    return cursor == end;
                }))
                throw new InvalidDataException("Incomplete terrain object block.");

            pending += BitOperations.PopCount(children) - SINGLE_ROOT;
            return pending == FIRST;
        });
        return complete ? cursor : throw new InvalidDataException("Missing terrain octree children.");
    }

    private int _Object(ReadOnlyMemory<byte> bytes, int start, int end)
    {
        if (end - start < WORD)
            throw new InvalidDataException("Truncated terrain object type.");

        var type = _Int(bytes, start);
        var stride = type switch
        {
            BRUSH => BRUSH_BYTES, DECAL => DECAL_BYTES, PLANT => PLANT_BYTES, VOLUME => VOLUME_BYTES,
            _ => throw new InvalidDataException($"Unsupported terrain object type {type}.")
        };
        if (stride > end - start)
            throw new InvalidDataException("Truncated terrain object.");

        if (type == BRUSH || type == PLANT)
        {
            var index = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Span[(start + MODEL)..]);
            var names = type == BRUSH ? models : plants;
            if (index >= names.Length)
                throw new InvalidDataException("Terrain model index is out of range.");

            var transform = type == BRUSH ? Matrix() : Matrix4x4.CreateScale(Float(PLANT_SCALE))
                * Matrix4x4.CreateRotationX(bytes.Span[start + ANGLE_X] * BYTE_TO_RADIANS)
                * Matrix4x4.CreateRotationY(bytes.Span[start + ANGLE_Y] * BYTE_TO_RADIANS)
                * Matrix4x4.CreateRotationZ(bytes.Span[start + ANGLE_Z] * BYTE_TO_RADIANS) * Matrix4x4.CreateTranslation(Vector(MATRIX));
            var layer = type == BRUSH ? BinaryPrimitives.ReadUInt16LittleEndian(bytes.Span[(start + LAYER)..]) : Brush.BASE_LAYER;
            brushes.Add(new(names[index], Vector(BOX_MIN), Vector(BOX_MAX), transform, null, layer));
        }

        return start + stride;

        float Float(int offset) => BinaryPrimitives.ReadSingleLittleEndian(bytes.Span[(start + offset)..]);
        Vector3 Vector(int offset) => new(Float(offset), Float(offset + WORD), Float(offset + WORD + WORD));
        float C(int index) => Float(MATRIX + WORD * index);
        Matrix4x4 Matrix() => new(C(FIRST), C(ROW), C(THIRD_ROW), BASIS_W, C(Y), C(ROW + Y), C(THIRD_ROW + Y), BASIS_W,
            C(Z), C(ROW + Z), C(THIRD_ROW + Z), BASIS_W, C(W), C(ROW + W), C(THIRD_ROW + W), AFFINE_W);
    }

    private static int _Int(ReadOnlyMemory<byte> bytes, int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes.Span[at..]);
}
