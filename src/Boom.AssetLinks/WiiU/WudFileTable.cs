using System.Buffers.Binary;
using System.Text;

namespace Boom.Remake.Assets.WiiU;

public readonly record struct WudSection(long Offset, long Length, ulong Owner, byte HashType);
public readonly record struct WudFile(string Path, long Offset, uint Length, ushort Section, ushort Flags);

public sealed class WudFileTable
{
    private readonly record struct Directory(int Index, int End, string Path);
    private readonly record struct Listing(ReadOnlyMemory<byte> Entries, ReadOnlyMemory<byte> Names, uint Factor, int Sections, List<WudFile> Files,
        Dictionary<int, Directory> Resume);
    [Flags] private enum EntryKind : byte { Directory = 1 }
    [Flags] private enum EntryFlags : ushort { ByteOffset = 4 }
    private const int START = 0, HEADER = 0x20, SECTION_BYTES = 0x20, ENTRY_BYTES = 0x10, SECTOR_BYTES = 0x8000;
    private const int FACTOR = 4, SECTION_COUNT = 8, SECTION_SIZE = 4, OWNER = 8, HASH_TYPE = 0x14;
    private const int TYPE = 0, NAME_HIGH = 1, NAME_LOW = 2, HIGH_BYTE_SCALE = 0x10000;
    private const int OFFSET = 4, LENGTH = 8, FLAGS = 12, SECTION = 14, FIRST_CHILD = 1;
    private const uint MAGIC = 0x46535400;
    private const char SEPARATOR = '/', BACKSLASH = '\\';
    private const string CURRENT = ".", PARENT = "..";
    public IReadOnlyList<WudSection> Sections { get; }
    public IReadOnlyList<WudFile> Files { get; }

    private WudFileTable(WudSection[] sections, List<WudFile> files) => (Sections, Files) = (Array.AsReadOnly(sections), files.AsReadOnly());

    public static WudFileTable Parse(ReadOnlyMemory<byte> data)
    {
        if (data.Length < HEADER || BinaryPrimitives.ReadUInt32BigEndian(data.Span) != MAGIC)
            throw new InvalidDataException("Missing Wii U FST header.");

        var factor = BinaryPrimitives.ReadUInt32BigEndian(data.Span[FACTOR..]);
        var sectionCount = BinaryPrimitives.ReadInt32BigEndian(data.Span[SECTION_COUNT..]);
        if (sectionCount < START || sectionCount > (data.Length - HEADER) / SECTION_BYTES)
            throw new InvalidDataException("Invalid FST section count.");

        var entries = data[(HEADER + sectionCount * SECTION_BYTES)..];
        if (entries.Length < ENTRY_BYTES || !_IsDirectory(entries.Span))
            throw new InvalidDataException("Missing FST root directory.");

        var count = BinaryPrimitives.ReadInt32BigEndian(entries.Span[LENGTH..]);
        if (count < FIRST_CHILD || count > entries.Length / ENTRY_BYTES)
            throw new InvalidDataException("Invalid FST entry count.");

        var sections = Enumerable.Range(START, sectionCount)
            .Select(index => _Section(data.Span[(HEADER + index * SECTION_BYTES)..])).ToArray();
        var names = entries[(count * ENTRY_BYTES)..];
        var files = new List<WudFile>();
        var resume = new Dictionary<int, Directory>();
        var root = new Directory(START, count, string.Empty);
        var listing = new Listing(entries, names, factor, sections.Length, files, resume);
        Enumerable.Range(FIRST_CHILD, count - FIRST_CHILD).Aggregate(root, (parent, index) => _Entry(listing, parent, index));
        return new(sections, files);
    }

    private static Directory _Entry(Listing listing, Directory parent, int index)
    {
        if (listing.Resume.Remove(index, out var prior))
            parent = prior;

        var entry = listing.Entries.Span.Slice(index * ENTRY_BYTES, ENTRY_BYTES);
        var path = parent.Path + SEPARATOR + _Name(listing.Names.Span, entry);
        var offset = BinaryPrimitives.ReadUInt32BigEndian(entry[OFFSET..]);
        var length = BinaryPrimitives.ReadUInt32BigEndian(entry[LENGTH..]);
        if (_IsDirectory(entry))
        {
            if (offset != parent.Index || length <= index || length > parent.End)
                throw new InvalidDataException($"Invalid FST directory range at {path}.");

            listing.Resume.TryAdd((int)length, parent);
            return new Directory(index, (int)length, path);
        }

        var section = BinaryPrimitives.ReadUInt16BigEndian(entry[SECTION..]);
        var flags = BinaryPrimitives.ReadUInt16BigEndian(entry[FLAGS..]);
        var address = ((EntryFlags)flags).HasFlag(EntryFlags.ByteOffset) ? offset : (ulong)offset * listing.Factor;
        if (section >= listing.Sections || address > long.MaxValue)
            throw new InvalidDataException($"Invalid FST location for {path}.");

        listing.Files.Add(new(path, (long)address, length, section, flags));
        return parent;
    }

    private static WudSection _Section(ReadOnlySpan<byte> entry) => new(
        (long)BinaryPrimitives.ReadUInt32BigEndian(entry) * SECTOR_BYTES,
        (long)BinaryPrimitives.ReadUInt32BigEndian(entry[SECTION_SIZE..]) * SECTOR_BYTES,
        BinaryPrimitives.ReadUInt64BigEndian(entry[OWNER..]), entry[HASH_TYPE]);

    private static bool _IsDirectory(ReadOnlySpan<byte> entry) => ((EntryKind)entry[TYPE]).HasFlag(EntryKind.Directory);

    private static string _Name(ReadOnlySpan<byte> names, ReadOnlySpan<byte> entry)
    {
        var offset = entry[NAME_HIGH] * HIGH_BYTE_SCALE + BinaryPrimitives.ReadUInt16BigEndian(entry[NAME_LOW..]);
        if (offset >= names.Length)
            throw new InvalidDataException("FST name starts outside the table.");

        var tail = names[offset..];
        var end = tail.IndexOf(byte.MinValue);
        if (end <= START)
            throw new InvalidDataException("Expected a nonempty, terminated FST name.");

        var name = Encoding.UTF8.GetString(tail[..end]);
        if (name is CURRENT or PARENT || name.Contains(SEPARATOR) || name.Contains(BACKSLASH))
            throw new InvalidDataException("Expected an FST path component.");

        return name;
    }
}
