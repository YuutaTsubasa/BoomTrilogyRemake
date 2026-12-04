using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldArchiveDirectoryChecks
{
    private sealed class SparseHeaders : MemoryStream
    {
        public int BytesRead { get; private set; }
        public override long Length => PREFIX + ARCHIVE_BYTES + SUFFIX;
        public override long Position { get; set; } = PREFIX;

        public override int Read(Span<byte> buffer)
        {
            var (tag, size) = Position switch
            {
                PREFIX => (MESH, int.MaxValue),
                SECOND => (LIGHT, SIZE_BYTES),
                _ => throw new InvalidOperationException("Only archive headers should be read.")
            };
            Assert.AreEqual(HEADER, buffer.Length);
            Encoding.ASCII.GetBytes(tag, buffer);
            BinaryPrimitives.WriteInt32LittleEndian(buffer[TAG_BYTES..], size);
            Position += HEADER;
            BytesRead += HEADER;
            return HEADER;
        }
    }

    private const string MESH = "MESH", LIGHT = "LITB";
    private const int TAG_BYTES = 4, SIZE_BYTES = sizeof(int), HEADER = TAG_BYTES + SIZE_BYTES, TWO_HEADERS = HEADER + HEADER;
    private const int PREFIX = 19, SUFFIX = 11, MISSING = 1, START = 0;
    private const long FIRST_BYTES = TAG_BYTES + (long)int.MaxValue, SECOND = PREFIX + FIRST_BYTES, ARCHIVE_BYTES = FIRST_BYTES + HEADER;

    [TestMethod]
    public void SkipsARegionLargerThanTwoGiBReadingOnlyItsHeaders()
    {
        using var source = new SparseHeaders();
        var archive = new HandheldArchiveDirectory(source, ARCHIVE_BYTES);
        var roots = archive.Roots();
        Assert.AreEqual(START, source.BytesRead);
        var chunks = roots.ToArray();
        Assert.AreEqual(TWO_HEADERS, source.BytesRead);
        Assert.AreEqual(new HandheldChunkRegion(MESH, PREFIX + HEADER, int.MaxValue - SIZE_BYTES), chunks.First());
        Assert.AreEqual(new HandheldChunkRegion(LIGHT, SECOND + HEADER, START), chunks.Last());
        Assert.AreEqual(MESH, roots.First().Tag);
    }

    [TestMethod]
    public void KeepsAnEmbeddedArchiveInsideItsDeclaredBounds()
    {
        using var source = new SparseHeaders();
        Assert.ThrowsExactly<InvalidDataException>(() => new HandheldArchiveDirectory(source, ARCHIVE_BYTES + SUFFIX + MISSING));
        var archive = new HandheldArchiveDirectory(source, ARCHIVE_BYTES - MISSING);
        Assert.ThrowsExactly<InvalidDataException>(() => archive.Roots().ToArray());
        Assert.ThrowsExactly<InvalidDataException>(() => archive.Children(new(MESH, PREFIX - MISSING, HEADER)));
        Assert.ThrowsExactly<InvalidDataException>(() => archive.Children(new(LIGHT, SECOND, HEADER)));
        Assert.AreEqual(HEADER, source.BytesRead);
    }
}
