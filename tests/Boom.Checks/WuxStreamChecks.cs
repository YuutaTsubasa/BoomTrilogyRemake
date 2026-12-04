using System.Buffers.Binary;
using Boom.Remake.Assets.WiiU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class WuxStreamChecks
{
    private const int HEADER = 32, SECTOR = 8, LENGTH = 20, SIZE_FIELD = 8, LENGTH_FIELD = 16;
    private const int FIRST = 0, SECOND = 1, LAST = 2, INDEX = sizeof(uint), DATA = 48, END = DATA + SECTOR * LAST;
    private const int END_TAIL = 4, OFFSET = 3, MISSING = 70, PAGE_BOUNDARY = 1024;
    private const uint MAGIC = 0x30585557, FORMAT = 0x1099d02e;
    private const string IMAGE = "input.wux";
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void ExpandsReorderedSharedSectorsAndLimitsTheLastSector()
    {
        var file = _File();
        var first = file[DATA..(DATA + SECTOR)];
        var second = file[(DATA + SECTOR)..];
        byte[] expected = [.. second, .. first, .. second[..END_TAIL]];
        using var stream = _Open(file);
        Assert.AreEqual((long)LENGTH, stream.Length);
        var output = new byte[LENGTH];
        stream.ReadExactly(output);
        CollectionAssert.AreEqual(expected, output);
        Assert.AreEqual(FIRST, stream.Read(output));
        stream.Seek(-END_TAIL, SeekOrigin.End);
        stream.ReadExactly(output.AsSpan(OFFSET, END_TAIL));
        CollectionAssert.AreEqual(second[..END_TAIL], output[OFFSET..(OFFSET + END_TAIL)]);
    }

    [TestMethod]
    public void RefillsIndexPageAcrossBoundaryAndAfterSeekingBack()
    {
        var sectors = PAGE_BOUNDARY + SECOND;
        var data = HEADER + sectors * INDEX;
        var aligned = data + (SECTOR - data % SECTOR) % SECTOR;
        var bytes = new byte[aligned + SECTOR * LAST];
        _File()[..HEADER].CopyTo(bytes, FIRST);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(LENGTH_FIELD), sectors * SECTOR);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(data - INDEX), SECOND);
        bytes[aligned + SECTOR] = MISSING;
        using var stream = _Open(bytes);
        stream.Position = PAGE_BOUNDARY * SECTOR - SECOND;
        var result = new byte[LAST];
        stream.ReadExactly(result);
        Assert.AreEqual((byte)MISSING, result[SECOND]);
        stream.Position = FIRST;
        Assert.AreEqual(FIRST, stream.ReadByte());
    }

    [TestMethod]
    public void RejectsAnIncompleteIndexAndReleasesTheImage()
    {
        var file = _File();
        BinaryPrimitives.WriteInt64LittleEndian(file.AsSpan(LENGTH_FIELD), long.MaxValue);
        Assert.ThrowsExactly<InvalidDataException>(() => _Open(file));
        using var replaced = _Open(_File());
        Assert.AreEqual((long)LENGTH, replaced.Length);
    }

    [TestMethod]
    public void ExposesAReadOnlyStream()
    {
        using var stream = _Open(_File());
        Assert.IsFalse(stream.CanWrite);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.WriteByte(FIRST));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.SetLength(SECTOR));
    }

    [TestMethod]
    public void ReportsInvalidMappingBeforeAdvancing()
    {
        var file = _File();
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(HEADER), MISSING);
        using var stream = _Open(file);
        Assert.ThrowsExactly<InvalidDataException>(() => stream.ReadByte());
        Assert.AreEqual((long)FIRST, stream.Position);
    }

    private WuxStream _Open(byte[] bytes)
    {
        var path = Path.Combine(_directory.FullName, IMAGE);
        File.WriteAllBytes(path, bytes);
        return new(path);
    }

    private static byte[] _File()
    {
        var bytes = new byte[END];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, MAGIC);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(INDEX), FORMAT);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(SIZE_FIELD), SECTOR);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(LENGTH_FIELD), LENGTH);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(HEADER), SECOND);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(HEADER + LAST * INDEX), SECOND);
        Enumerable.Range(DATA, END - DATA).ToList().ForEach(i => bytes[i] = (byte)i);
        return bytes;
    }
}
