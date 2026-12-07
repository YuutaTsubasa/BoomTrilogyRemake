using System.Buffers.Binary;
using System.Text;

namespace Boom.Checks;

internal static class CardFilesFixture
{
    private const int IVFC = 1024, LEVEL = 1152, LEVEL_SIZE = 0x44, BLOCK = 0x4c, EXPONENT = 7;
    private const int HEADER = 40, DIRECTORIES_FIELD = 12, FILES_FIELD = 28, DATA_FIELD = 36;
    private const int DIRECTORY_BYTES = 24, SIBLING = 4, CHILD_DIR = 8, FIRST_FILE = 12, DATA_OFFSET = 8;
    private const int SIZE = 16, NAME_BYTES = 28, NAME = 32, NONE = -1, ROOT = 0, WORD = sizeof(int), NEXT = 1;
    private const int SECTOR = 512, LAST = 1;
    private const char SEPARATOR = '/';

    public static byte[] Image(string product, params (string Name, byte[] Data)[] files) => Image(product, null, files);

    public static byte[] Image(string product, string? folder, params (string Name, byte[] Data)[] files)
    {
        var folders = folder?.Split(SEPARATOR) ?? [];
        var directoryBytes = DIRECTORY_BYTES;
        var offsets = folders.Select(name =>
        {
            var offset = directoryBytes;
            directoryBytes += EntrySize(DIRECTORY_BYTES, name);
            return offset;
        }).ToArray();
        var parent = offsets.LastOrDefault();
        var fileTable = HEADER + directoryBytes;
        var sizes = files.Select(file => EntrySize(NAME, file.Name)).ToArray();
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
        Put(root + CHILD_DIR, folder == null ? NONE : offsets[ROOT]);
        Put(root + FIRST_FILE, folder == null ? ROOT : NONE);
        Array.ForEach(Enumerable.Range(ROOT, folders.Length).ToArray(), index =>
        {
            var child = root + offsets[index];
            var leaf = index + NEXT == folders.Length;
            Put(child, index == ROOT ? ROOT : offsets[index - NEXT]);
            Put(child + SIBLING, NONE);
            Put(child + CHILD_DIR, leaf ? NONE : offsets[index + NEXT]);
            Put(child + FIRST_FILE, leaf ? ROOT : NONE);
            Put(child + DIRECTORY_BYTES - WORD, Encoding.Unicode.GetBytes(folders[index], card.AsSpan(child + DIRECTORY_BYTES)));
        });

        var relative = ROOT;
        var offset = ROOT;
        Array.ForEach(Enumerable.Range(ROOT, files.Length).ToArray(), index =>
        {
            var entry = LEVEL + fileTable + relative;
            var file = files[index];
            relative += sizes[index];
            Put(entry, parent);
            Put(entry + SIBLING, index + NEXT == files.Length ? NONE : relative);
            Put(entry + DATA_OFFSET, offset);
            Put(entry + SIZE, file.Data.Length);
            Put(entry + NAME_BYTES, Encoding.Unicode.GetBytes(file.Name, card.AsSpan(entry + NAME)));
            file.Data.CopyTo(card, LEVEL + data + offset);
            offset += file.Data.Length;
        });
        return card;

        void Put(int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(card.AsSpan(at), value);
        static int EntrySize(int header, string name) => (header + Encoding.Unicode.GetByteCount(name) + WORD - LAST) / WORD * WORD;
    }
}
