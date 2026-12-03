using System.Buffers.Binary;
using System.Text;

namespace Boom.Remake.Assets;

public sealed class Fsb5DspBank
{
    private sealed record Entry(string Name, Fsb5Sample Header, ReadOnlyMemory<byte> Data);
    private const int MODE_BYTES = sizeof(ulong), NAME_OFFSET_BYTES = sizeof(int);
    private const int HEADER = 60, VERSION = 4, COUNT = 8, HEADERS_SIZE = 12, NAMES_SIZE = 16, AUDIO_SIZE = 20, CODEC = 24;
    private const int FIRST = 0, NEXT = 1, SUPPORTED_VERSION = 1, DSP_ADPCM = 6;
    private const int FRAME_BYTES = 8, FRAME_SAMPLES = 14;
    private const byte TERMINATOR = 0;
    private static readonly byte[] MAGIC = "FSB5"u8.ToArray();
    private readonly Dictionary<string, Entry> _entries;

    public Fsb5DspBank(ReadOnlyMemory<byte> file)
    {
        if (file.Length < HEADER || !file.Span.StartsWith(MAGIC) || Word(VERSION) != SUPPORTED_VERSION || Word(CODEC) != DSP_ADPCM)
            throw new InvalidDataException("Expected an FSB5 version 1 DSP ADPCM bank.");

        var count = Word(COUNT);
        var headersSize = Word(HEADERS_SIZE);
        var namesSize = Word(NAMES_SIZE);
        var audioSize = Word(AUDIO_SIZE);
        if (count < FIRST || headersSize < (long)count * MODE_BYTES || namesSize < (long)count * NAME_OFFSET_BYTES || audioSize < FIRST
            || (long)HEADER + headersSize + namesSize + audioSize != file.Length)
            throw new InvalidDataException("FSB5 section lengths do not match the file.");

        var headers = new Fsb5SampleHeaders(file.Slice(HEADER, headersSize));
        var names = file.Slice(HEADER + headersSize, namesSize);
        var audio = file[(HEADER + headersSize + namesSize)..];
        var samples = Enumerable.Range(FIRST, count).Select(_ => headers.Read()).ToArray();
        if (!headers.Complete)
            throw new InvalidDataException("Unused bytes in FSB5 sample header area.");

        _entries = samples.Select(EntryAt).DistinctBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(e => e.Name, StringComparer.OrdinalIgnoreCase);

        int Word(int offset) => BinaryPrimitives.ReadInt32LittleEndian(file.Span[offset..]);

        Entry EntryAt(Fsb5Sample sample, int index)
        {
            var end = index + NEXT < count ? samples[index + NEXT].Offset : audio.Length;
            var required = ((sample.Frames + (long)FRAME_SAMPLES - NEXT) / FRAME_SAMPLES) * FRAME_BYTES * sample.Coefficients.Length;
            if (sample.Offset > end || end > audio.Length || required > end - sample.Offset)
                throw new InvalidDataException("FSB5 DSP blocks exceed the sample's audio area.");

            var nameOffset = BinaryPrimitives.ReadInt32LittleEndian(names.Span[(index * NAME_OFFSET_BYTES)..]);
            if (nameOffset < count * NAME_OFFSET_BYTES || nameOffset >= names.Length)
                throw new InvalidDataException("FSB5 name points outside the string table.");

            var name = names.Span[nameOffset..];
            var stop = name.IndexOf(TERMINATOR);
            if (stop <= FIRST)
                throw new InvalidDataException("Expected a nonempty terminated FSB5 sample name.");

            return new(Encoding.UTF8.GetString(name[..stop]), sample, audio.Slice(sample.Offset, (int)required));
        }
    }

    public IEnumerable<string> Names => _entries.Keys;

    public PcmWave ReadSample(string name)
    {
        if (!_entries.TryGetValue(name, out var entry))
            throw new InvalidDataException($"Missing FSB5 sample: {name}");

        var sample = entry.Header;
        return new(sample.Rate, sample.Coefficients.Length, DspAdpcmDecoder.Decode(entry.Data, sample.Frames, sample.Coefficients), sample.Loop);
    }
}
