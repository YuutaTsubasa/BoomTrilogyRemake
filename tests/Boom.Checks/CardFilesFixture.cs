using System.Buffers.Binary;
using System.Text;

namespace Boom.Checks;

internal static class CardFilesFixture
{
    private const int IVFC = 1024, LEVEL = 1152, LEVEL_SIZE = 0x44, BLOCK = 0x4c, EXPONENT = 7;
    private const int HEADER = 40, DIRECTORIES_FIELD = 12, FILES_FIELD = 28, DATA_FIELD = 36;
    private const int DIRECTORY_BYTES = 24, SIBLING = 4, CHILD_DIR = 8, FIRST_FILE = 12, DATA_OFFSET = 8;
    private const int SIZE = 16, NAME_BYTES = 28, NAME = 32, NONE = -1, ROOT = 0, WORD = sizeof(int);
    private const int SECTOR = 512, LAST = 1;
    private const char SEPARATOR = '/';

    public static byte[] Image(string product, params (string Name, byte[] Data)[] files) => Image(product, null, files);

    public static byte[] Image(string product, string? folder, params (string Name, byte[] Data)[] files)
    {
        var directoryBytes = DIRECTORY_BYTES;
        var directories = new Dictionary<(int Parent, string Name), int>();
        int DirectoryOffset(int parent, string name)
        {
            if (directories.TryGetValue((parent, name), out var offset))
                return offset;

            offset = directoryBytes;
            directories.Add((parent, name), offset);
            directoryBytes += EntrySize(DIRECTORY_BYTES, name);
            return offset;
        }

        var baseFolder = folder?.Split(SEPARATOR).Aggregate(ROOT, DirectoryOffset) ?? ROOT;
        var entries = files.Select(file =>
        {
            var parts = file.Name.Split(SEPARATOR);
            return (Parent: parts.SkipLast(LAST).Aggregate(baseFolder, DirectoryOffset), Name: parts.Last(), file.Data);
        }).ToArray();
        var fileTable = HEADER + directoryBytes;
        var sizes = entries.Select(file => EntrySize(NAME, file.Name)).ToArray();
        var tableBytes = sizes.Sum();
        var data = fileTable + tableBytes;
        var length = data + files.Sum(file => file.Data.Length);
        var card = CardRomFsChecks.Image(product, (uint)((length + SECTOR - LAST) / SECTOR));
        Put(IVFC + LEVEL_SIZE, length);
        Put(IVFC + BLOCK, EXPONENT);
        Put(LEVEL, HEADER);
        Put(LEVEL + DIRECTORIES_FIELD, HEADER);
        Put(LEVEL + DIRECTORIES_FIELD + WORD, directoryBytes);
        Put(LEVEL + FILES_FIELD, fileTable);
        Put(LEVEL + FILES_FIELD + WORD, tableBytes);
        Put(LEVEL + DATA_FIELD, data);
        var root = LEVEL + HEADER;
        Put(root + CHILD_DIR, NONE);
        Put(root + FIRST_FILE, NONE);
        Array.ForEach(directories.OrderBy(pair => pair.Value).ToArray(), directory =>
        {
            var child = root + directory.Value;
            var (parent, name) = directory.Key;
            Put(child, parent);
            Prepend(root + parent + CHILD_DIR, child, directory.Value);
            Put(child + CHILD_DIR, NONE);
            Put(child + FIRST_FILE, NONE);
            Put(child + DIRECTORY_BYTES - WORD, Encoding.Unicode.GetBytes(name, card.AsSpan(child + DIRECTORY_BYTES)));
        });

        var relative = ROOT;
        var offset = ROOT;
        Array.ForEach(Enumerable.Range(ROOT, files.Length).ToArray(), index =>
        {
            var entry = LEVEL + fileTable + relative;
            var file = entries[index];
            Put(entry, file.Parent);
            Prepend(root + file.Parent + FIRST_FILE, entry, relative);
            relative += sizes[index];
            Put(entry + DATA_OFFSET, offset);
            Put(entry + SIZE, file.Data.Length);
            Put(entry + NAME_BYTES, Encoding.Unicode.GetBytes(file.Name, card.AsSpan(entry + NAME)));
            file.Data.CopyTo(card, LEVEL + data + offset);
            offset += file.Data.Length;
        });
        return card;

        void Prepend(int head, int entry, int position)
        {
            Put(entry + SIBLING, BinaryPrimitives.ReadInt32LittleEndian(card.AsSpan(head)));
            Put(head, position);
        }

        void Put(int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(card.AsSpan(at), value);
        static int EntrySize(int header, string name) => (header + Encoding.Unicode.GetByteCount(name) + WORD - LAST) / WORD * WORD;
    }
}
