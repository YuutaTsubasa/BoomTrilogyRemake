using System.Buffers.Binary;
using System.Numerics;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CryTerrainBrushChecks
{
    private const int FIRST = 0, ONE = 1, TWO = 2, VERSION = 24, HEIGHT = 8, UNIT = 12, COUNT = 36, NAMES = 40, NAME_SIZE = 256;
    private const int NODE = NAMES + NAME_SIZE, HEADER = 32, MASK = 2, OCTREE = 4, EXTENT = 16, BLOCK = 28, WORD = sizeof(int);
    private const int BRUSH = 104, LAYER = 28, LEVEL = 7, MATRIX = 44, DIAGONAL = 20, X = 12, Y = 28, Z = 44, AXES = 3;
    private const int INDOOR_HEADER = 20, SIZE = 4, AREAS = 8, AREA_SIZE = 264, OBJECTS = 84, AREA_VERSION = 2, INDOOR_VERSION = 6;
    private const string MODEL = "a.cgf";
    private static readonly byte[] NAME = "a.cgf"u8.ToArray();

    [TestMethod]
    public void TerrainSubtreeAndIndoorTreeShareTheModelTableAndPreservePlacement()
    {
        var outdoor = _Outdoor();
        var indoor = _Indoor();
        var placements = CryTerrainBrushes.Read(outdoor, indoor);
        Assert.HasCount(TWO, placements);
        Assert.IsTrue(placements.All(brush => brush.Path == MODEL && brush.Layer == LEVEL));
        Assert.AreEqual(new Vector3(ONE, TWO, AXES), placements[FIRST].Transform.Translation);
        Assert.AreEqual(Matrix4x4.Identity with { Translation = new(TWO, TWO, AXES) }, placements[ONE].Transform);
        Assert.HasCount(ONE, CryTerrainBrushes.Read(outdoor));
    }

    [TestMethod]
    public void MissingChildAndInconsistentIndoorAreaFail()
    {
        var outdoor = _Outdoor();
        outdoor[NODE + MASK] = AXES;
        Assert.ThrowsExactly<InvalidDataException>(() => CryTerrainBrushes.Read(outdoor));
        var indoor = _Indoor();
        BinaryPrimitives.WriteInt32LittleEndian(indoor.AsSpan(INDOOR_HEADER + OBJECTS), BRUSH);
        Assert.ThrowsExactly<InvalidDataException>(() => CryTerrainBrushes.Read(_Outdoor(), indoor));
    }

    private static byte[] _Outdoor()
    {
        var bytes = new byte[NODE + HEADER + HEADER + BRUSH];
        bytes[FIRST] = VERSION;
        _Put(bytes, HEIGHT, LEVEL);
        _Put(bytes, UNIT, ONE);
        _Put(bytes, COUNT, ONE);
        NAME.CopyTo(bytes, NAMES);
        bytes[NODE] = OCTREE;
        bytes[NODE + MASK] = ONE;
        Array.ForEach(Enumerable.Range(FIRST, AXES).ToArray(), axis =>
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(NODE + EXTENT + axis * WORD), LEVEL));
        _Brush(bytes, NODE + HEADER, ONE);
        return bytes;
    }

    private static byte[] _Indoor()
    {
        var bytes = new byte[INDOOR_HEADER + AREA_SIZE + HEADER + BRUSH];
        _Put(bytes, FIRST, INDOOR_VERSION);
        _Put(bytes, SIZE, bytes.Length);
        _Put(bytes, AREAS, ONE);
        _Put(bytes, INDOOR_HEADER, AREA_VERSION);
        _Put(bytes, INDOOR_HEADER + OBJECTS, HEADER + BRUSH);
        _Brush(bytes, INDOOR_HEADER + AREA_SIZE, TWO);
        return bytes;
    }

    private static void _Brush(byte[] bytes, int start, int x)
    {
        bytes[start] = OCTREE;
        _Put(bytes, start + BLOCK, BRUSH);
        var record = start + HEADER;
        _Put(bytes, record, ONE);
        bytes[record + LAYER] = LEVEL;
        Array.ForEach(Enumerable.Range(FIRST, AXES).ToArray(), axis =>
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(record + MATRIX + axis * DIAGONAL), ONE));
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(record + MATRIX + X), x);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(record + MATRIX + Y), TWO);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(record + MATRIX + Z), AXES);
    }

    private static void _Put(byte[] bytes, int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at), value);
}
