using System.Buffers.Binary;

namespace Boom.Remake.Assets;

internal sealed class RiffWaveChunks
{
    private const int FORM_HEADER = 12, CHUNK_HEADER = 8, TAG_BYTES = 4, WORD = 2, FIRST = 0;
    private const byte SPACE = 32, LAST_PRINTABLE = 126;
    private static readonly byte[] RIFF = "RIFF"u8.ToArray(), WAVE = "WAVE"u8.ToArray();
    private static readonly byte[] FORMAT = "fmt "u8.ToArray(), DATA = "data"u8.ToArray(), SAMPLER = "smpl"u8.ToArray();
    private int _offset = FORM_HEADER;
    private Range? _format, _data, _sampler;

    public RiffWaveChunks(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < FORM_HEADER || !bytes.StartsWith(RIFF) || !bytes[CHUNK_HEADER..].StartsWith(WAVE)
            || BinaryPrimitives.ReadUInt32LittleEndian(bytes[TAG_BYTES..]) != bytes.Length - CHUNK_HEADER)
            throw new InvalidDataException("Expected a RIFF/WAVE container.");
    }

    public Range Format => _format ?? throw new InvalidDataException("Missing WAV format.");
    public Range Data => _data ?? throw new InvalidDataException("Missing WAV data.");
    public Range Sampler => _sampler.GetValueOrDefault();

    public bool TakeWriterLayout(ReadOnlySpan<byte> bytes)
    {
        if (!bytes[_offset..].StartsWith(FORMAT))
            return false;

        _Take(bytes);
        if (!bytes[_offset..].StartsWith(DATA))
            return false;

        _Take(bytes);
        if (bytes[_offset..].StartsWith(SAMPLER))
            _Take(bytes);
        return _offset == bytes.Length;
    }

    public void TakeRemaining(ReadOnlyMemory<byte> bytes)
    {
        var limit = (bytes.Length - _offset) / CHUNK_HEADER;
        if (_offset == bytes.Length)
            return;

        var complete = Enumerable.Range(FIRST, limit).Any(_ =>
        {
            _Take(bytes.Span);
            return _offset == bytes.Length;
        });
        if (!complete)
            throw new InvalidDataException("Incomplete WAV chunk header.");
    }

    private void _Take(ReadOnlySpan<byte> bytes)
    {
        var chunk = bytes[_offset..];
        if (chunk.Length < CHUNK_HEADER || chunk[..TAG_BYTES].ContainsAnyExceptInRange(SPACE, LAST_PRINTABLE))
            throw new InvalidDataException("Invalid WAV chunk header.");

        var size = BinaryPrimitives.ReadUInt32LittleEndian(chunk[TAG_BYTES..]);
        var padded = (long)size + size % WORD;
        if (padded > chunk.Length - CHUNK_HEADER)
            throw new InvalidDataException("WAV chunk overruns the RIFF container.");

        var start = _offset + CHUNK_HEADER;
        var end = start + (int)size;
        if (chunk.StartsWith(FORMAT))
            _Set(ref _format, start..end);
        else if (chunk.StartsWith(DATA))
        {
            if (_format == null)
                throw new InvalidDataException("WAV data precedes its format.");

            _Set(ref _data, start..end);
        }
        else if (chunk.StartsWith(SAMPLER))
            _Set(ref _sampler, _offset..end);
        _offset = start + (int)padded;
    }

    private static void _Set(ref Range? slot, Range value) =>
        slot = slot == null ? value : throw new InvalidDataException("Duplicate WAV format, data or sampler chunk.");
}
