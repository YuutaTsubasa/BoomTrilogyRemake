using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Text;

namespace Boom.Remake.Assets.WiiU;

public static class LyricMovieCaptions
{
    private const int START = 0, WORD = sizeof(int), UNIT = sizeof(char), NEXT = 1, FRAME_COUNT = 8;
    private const int STRING_COLUMNS = 2, CAPTION_COLUMNS = 3, STRINGS = 16, CAPTIONS = 20, RATE = 28, MILLISECONDS = 1000;
    private static readonly byte[] BINK = "KB2"u8.ToArray();
    public const int HEADER = RATE + WORD + WORD;

    internal static ImmutableArray<MovieCaption> FromArchive(ReadOnlyMemory<byte> archive, string source, ReadOnlyMemory<byte> header)
    {
        const string FRAME_DIRECTORY = "../localization/bink/cooked/", TABLE = ".bcsv", STRINGS_SUFFIX = "/strings.bcsv";
        var entries = CryArchive.DefaultAssets(CryArchive.Read(archive)).ToArray();
        var frames = CryArchive.FindDefault(entries, FRAME_DIRECTORY + Path.GetFileNameWithoutExtension(source) + TABLE);
        var tables = entries.Where(entry => entry.Name.EndsWith(STRINGS_SUFFIX, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (tables is not [var strings])
            throw new InvalidDataException("Expected one localized strings table.");

        return Read(strings.Decode(), frames.Decode(), header);
    }

    public static ImmutableArray<MovieCaption> Read(ReadOnlyMemory<byte> strings, ReadOnlyMemory<byte> cues, ReadOnlyMemory<byte> movie)
    {
        if (movie.Length < HEADER || !movie.Span.StartsWith(BINK))
            throw new InvalidDataException("Expected a Bink 2 movie header.");

        var frames = BinaryPrimitives.ReadUInt32LittleEndian(movie.Span[FRAME_COUNT..]);
        var numerator = BinaryPrimitives.ReadUInt32LittleEndian(movie.Span[RATE..]);
        var denominator = BinaryPrimitives.ReadUInt32LittleEndian(movie.Span[(RATE + WORD)..]);
        if (frames == START || numerator == START || denominator == START)
            throw new InvalidDataException("Invalid movie timing.");

        var table = _Strings(strings);
        var count = _Count(cues, CAPTIONS, CAPTION_COLUMNS);
        if (CAPTIONS + count * WORD * CAPTION_COLUMNS != cues.Length)
            throw new InvalidDataException("Unexpected caption frame table length.");

        return [..Enumerable.Range(START, count).Select(Caption).Where(cue => !string.IsNullOrWhiteSpace(cue.Text)).OrderBy(cue => cue.StartMilliseconds)];

        MovieCaption Caption(int index)
        {
            var start = _Word(cues, CAPTIONS + WORD * index);
            var end = _Word(cues, CAPTIONS + WORD * (count + index));
            var id = _Word(cues, CAPTIONS + WORD * (count + count + index));
            if (start < START || end <= start || end > frames || !table.TryGetValue(id, out var text))
                throw new InvalidDataException("Invalid caption frame interval or missing localized string.");

            return new(Time(start), Time(end), string.Empty, text);
        }

        int Time(int frame)
        {
            var milliseconds = Math.Round((double)frame * denominator * MILLISECONDS / numerator, MidpointRounding.AwayFromZero);
            return milliseconds <= int.MaxValue ? (int)milliseconds : throw new InvalidDataException("Caption time exceeds the runtime range.");
        }
    }

    private static Dictionary<int, string> _Strings(ReadOnlyMemory<byte> data)
    {
        var count = _Count(data, STRINGS, STRING_COLUMNS);
        var pool = STRINGS + count * WORD * STRING_COLUMNS;
        var bytes = data.Length - pool;
        if (bytes % UNIT != START)
            throw new InvalidDataException("Misaligned UTF-16 string pool.");

        return Enumerable.Range(START, count).Aggregate(new Dictionary<int, string>(count), (table, index) =>
        {
            var first = Offset(index);
            var last = index + NEXT == count ? bytes / UNIT : Offset(index + NEXT);
            if (first < START || first >= last || last > bytes / UNIT)
                throw new InvalidDataException("Invalid localized string span.");

            var value = data.Span.Slice(pool + first * UNIT, (last - first) * UNIT);
            if (BinaryPrimitives.ReadUInt16BigEndian(value[^UNIT..]) != START)
                throw new InvalidDataException("Unterminated localized string.");

            if (!table.TryAdd(_Word(data, STRINGS + WORD * index), Encoding.BigEndianUnicode.GetString(value[..^UNIT])))
                throw new InvalidDataException("Duplicate localized string ID.");

            return table;
        });

        int Offset(int index) => _Word(data, STRINGS + (count + index) * WORD);
    }

    private static int _Count(ReadOnlyMemory<byte> data, int header, int columns)
    {
        if (data.Length < header || _Word(data, WORD) != columns)
            throw new InvalidDataException("Invalid localized table header.");

        var count = _Word(data, START);
        return count >= START && count <= (data.Length - header) / (columns * WORD)
            ? count : throw new InvalidDataException("Invalid localized table row count.");
    }

    private static int _Word(ReadOnlyMemory<byte> data, int offset) => BinaryPrimitives.ReadInt32BigEndian(data.Span[offset..]);
}
