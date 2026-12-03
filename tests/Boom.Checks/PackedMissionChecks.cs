using System.Text;
using System.IO.Compression;
using System.Xml.Linq;
using Boom.Remake.Assets.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class PackedMissionChecks
{
    private const string HEADER = "pbxml\0", TEXT_XML = "<root id=\"test\"><a>hello</a><b /></root>";
    private const string ROOT = "\u0002\u0001root\0id\0test\0\0";
    private const string FIRST_CHILD = "\0\0a\0hello\0", LAST_CHILD = "\0\0b\0\0";
    private const string NESTED = "\u0001\0n\0\0\0";
    private const int FIRST = 0, ONE_BYTE = 1, RADIX = 128, DEPTH = 258;
    private const char TERMINATOR = '\0';
    private const byte TWO_DIGITS = 129, FINAL_CHILD = 0;

    [TestMethod]
    public void PackedXmlAndPlainXmlRecoverTheSameNamesValuesAndChildren()
    {
        var bytes = Encoding.UTF8.GetBytes(HEADER + ROOT).Concat([(byte)FIRST_CHILD.Length])
            .Concat(Encoding.UTF8.GetBytes(FIRST_CHILD)).Append(FINAL_CHILD).Concat(Encoding.UTF8.GetBytes(LAST_CHILD)).ToArray();
        using var packed = new MemoryStream(bytes);
        using var plain = new MemoryStream(Encoding.UTF8.GetBytes(TEXT_XML));
        Assert.IsTrue(XNode.DeepEquals(CryMissionDocument.Read(plain), CryMissionDocument.Read(packed)));
        Assert.IsTrue(packed.CanRead);
    }

    [TestMethod]
    [DataRow(TEXT_XML, "root")]
    [DataRow(HEADER + LAST_CHILD, "b")]
    public void MissionCanBeReadFromANonSeekableSource(string input, string rootName)
    {
        using var compressed = new MemoryStream();
        using (var writer = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
            writer.Write(Encoding.UTF8.GetBytes(input));

        compressed.Position = FIRST;
        using var reader = new GZipStream(compressed, CompressionMode.Decompress);
        Assert.IsFalse(reader.CanSeek);
        Assert.AreEqual(rootName, CryMissionDocument.Read(reader).Root!.Name.LocalName);
    }

    [TestMethod]
    public void MultiByteOffsetBoundsOnlyTheFirstSibling()
    {
        const string NODE = "\0\0a\0", PAD = "x";
        var padding = string.Concat(Enumerable.Repeat(PAD, RADIX - NODE.Length - ONE_BYTE));
        var body = NODE + padding + TERMINATOR;
        var bytes = Encoding.UTF8.GetBytes(HEADER + ROOT).Concat([TWO_DIGITS, FINAL_CHILD])
            .Concat(Encoding.UTF8.GetBytes(body)).Append(FINAL_CHILD).Concat(Encoding.UTF8.GetBytes(LAST_CHILD)).ToArray();
        using var input = new MemoryStream(bytes);
        var elements = CryMissionDocument.Read(input).Root!.Elements().ToArray();
        Assert.AreEqual(padding, elements[FIRST].Value);
        Assert.AreEqual(string.Empty, elements[^ONE_BYTE].Value);
    }

    [TestMethod]
    [DataRow("\u0001\0n\0\0\u007f")]
    [DataRow("\0\0unterminated")]
    [DataRow("\0\0n\0\0trailing")]
    [DataRow("\0\u0002n\0a\0one\0a\0two\0\0")]
    [DataRow("\u0002\0n\0\0\0\0\0a\0\0")]
    public void BrokenPackedTreeIsRejected(string body)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(HEADER + body));
        Assert.ThrowsExactly<InvalidDataException>(() => CryMissionDocument.Read(input));
    }

    [TestMethod]
    public void DeepOrOverflowingNodesFailWhileDecoding()
    {
        var deep = HEADER + string.Concat(Enumerable.Repeat(NESTED, DEPTH)) + LAST_CHILD;
        using var nested = new MemoryStream(Encoding.UTF8.GetBytes(deep));
        Assert.ThrowsExactly<InvalidDataException>(() => CryMissionDocument.Read(nested));
        const int TOO_MANY_DIGITS = 8;
        var bytes = Encoding.UTF8.GetBytes(HEADER).Concat(Enumerable.Repeat(byte.MaxValue, TOO_MANY_DIGITS)).Append(FINAL_CHILD).ToArray();
        using var huge = new MemoryStream(bytes);
        Assert.ThrowsExactly<InvalidDataException>(() => CryMissionDocument.Read(huge));
    }
}
