using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Assets.Handheld;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CardAssetChecks
{
    private const int IVFC = 1024, BLOCK = 128, EXPONENT = 7, LEVEL = IVFC + BLOCK, LEVEL_SIZE = 192;
    private const int LEVEL_LENGTH_FIELD = 0x44, BLOCK_FIELD = 0x4c;
    private const int HEADER = 40, DIR = 40, DIR_BYTES = 56, FILES = 96, FILE_BYTES = 72, DATA = 176;
    private const int DIR_OFFSET = 12, DIR_LENGTH = 16, FILE_OFFSET = 28, FILE_LENGTH = 32, FILE_DATA = 36;
    private const int ROOT = 0, NONE = -1, SIBLING = 4, CHILD = 8, CHILD_FILE = 12, DIR_NAME_LENGTH = 20, DIR_NAME = 24;
    private const int SECOND_DIR = 24, SECOND_FILE = 36, FILE_NAME = 32, FILE_NAME_LENGTH = 28;
    private const int OFFSET = 8, SIZE = 16, FIRST_SIZE = 2, SECOND_SIZE = 4;
    private const string IMAGE = "card.cci", FOLDER = "Art", FIRST_NAME = "a", SECOND_NAME = "Ω", LOOKUP = "/Art/Ω";
    private const string WRONG_CASE = "/art/Ω", PARENT = "/Art/../a";
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void CopiesTheNamedSiblingByCaseSensitiveUtf16Path()
    {
        var card = _Card();
        using var reader = _Open(card);
        using var output = new MemoryStream();
        reader.CopyTo(LOOKUP, output);
        var start = LEVEL + DATA + FIRST_SIZE;
        CollectionAssert.AreEqual(card[start..(start + SECOND_SIZE)], output.ToArray());
        Assert.ThrowsExactly<FileNotFoundException>(() => reader.CopyTo(WRONG_CASE, output));
        Assert.ThrowsExactly<InvalidDataException>(() => reader.CopyTo(PARENT, output));
    }

    [TestMethod]
    public void RejectsCyclicSiblingsAndOutOfBoundsFileData()
    {
        var card = _Card();
        _Put(card, LEVEL + FILES + SIBLING, ROOT);
        using (var reader = _Open(card))
            Assert.ThrowsExactly<InvalidDataException>(() => reader.CopyTo(LOOKUP, Stream.Null));

        card = _Card();
        _Put(card, LEVEL + FILES + SECOND_FILE + SIZE, LEVEL_SIZE);
        using var corrupt = _Open(card);
        Assert.ThrowsExactly<InvalidDataException>(() => corrupt.CopyTo(LOOKUP, Stream.Null));
    }

    private CardAssetReader _Open(byte[] card)
    {
        var path = Path.Combine(_directory.FullName, IMAGE);
        File.WriteAllBytes(path, card);
        return new(path);
    }

    private static byte[] _Card()
    {
        var card = CardRomFsChecks.Image();
        _Put(card, IVFC + LEVEL_LENGTH_FIELD, LEVEL_SIZE);
        _Put(card, IVFC + BLOCK_FIELD, EXPONENT);
        _Put(card, LEVEL, HEADER);
        _Put(card, LEVEL + DIR_OFFSET, DIR);
        _Put(card, LEVEL + DIR_LENGTH, DIR_BYTES);
        _Put(card, LEVEL + FILE_OFFSET, FILES);
        _Put(card, LEVEL + FILE_LENGTH, FILE_BYTES);
        _Put(card, LEVEL + FILE_DATA, DATA);
        var root = LEVEL + DIR;
        _Put(card, root + CHILD, SECOND_DIR);
        _Put(card, root + CHILD_FILE, NONE);
        var child = root + SECOND_DIR;
        _Put(card, child + SIBLING, NONE);
        _Put(card, child + CHILD, NONE);
        _Put(card, child + CHILD_FILE, ROOT);
        _Put(card, child + DIR_NAME_LENGTH, Encoding.Unicode.GetBytes(FOLDER, card.AsSpan(child + DIR_NAME)));
        FileEntry(ROOT, SECOND_FILE, FIRST_NAME, ROOT, FIRST_SIZE);
        FileEntry(SECOND_FILE, NONE, SECOND_NAME, FIRST_SIZE, SECOND_SIZE);
        Enumerable.Range(ROOT, FIRST_SIZE + SECOND_SIZE).ToList().ForEach(i => card[LEVEL + DATA + i] = (byte)i);
        return card;

        void FileEntry(int relative, int sibling, string name, int offset, int size)
        {
            var at = LEVEL + FILES + relative;
            _Put(card, at, SECOND_DIR);
            _Put(card, at + SIBLING, sibling);
            _Put(card, at + OFFSET, offset);
            _Put(card, at + SIZE, size);
            _Put(card, at + FILE_NAME_LENGTH, Encoding.Unicode.GetBytes(name, card.AsSpan(at + FILE_NAME)));
        }
    }

    private static void _Put(byte[] bytes, int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at), value);
}
