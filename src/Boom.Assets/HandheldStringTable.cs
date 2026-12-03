using System.Buffers.Binary;
using System.Text;

namespace Boom.Remake.Assets;

public sealed class HandheldStringTable
{
    private const int HEADER_SIZE = 36, COUNT = 20, KEYS = 24, OFFSETS = 28, TEXT = 32;
    private const int WORD = sizeof(uint), KEY_ENTRY = sizeof(uint) + sizeof(int), FIRST = 0, TOKEN_PREFIX = 1;
    private const byte TERMINATOR = 0;
    private const int TERMINATOR_SIZE = sizeof(byte);
    private const uint HASH_FACTOR = 31, HASH_SEED = 0;
    private const char TOKEN_MARKER = '$';
    private static readonly byte[] MAGIC = "SSTRN3DS"u8.ToArray();
    private static readonly UTF8Encoding UTF8 = new(false, true);
    private readonly Dictionary<uint, string> _entries;

    private HandheldStringTable(Dictionary<uint, string> entries) => _entries = entries;

    public int Count => _entries.Count;

    public static HandheldStringTable Read(ReadOnlyMemory<byte> bytes)
    {
        if (bytes.Length < HEADER_SIZE || !bytes.Span.StartsWith(MAGIC))
            throw new InvalidDataException("Expected a handheld string table header.");

        var count = _Int(bytes, COUNT);
        var keys = _Int(bytes, KEYS);
        var offsets = _Int(bytes, OFFSETS);
        var text = _Int(bytes, TEXT);
        if (count < FIRST || keys < HEADER_SIZE || offsets < keys + (long)count * KEY_ENTRY
            || text < offsets + (long)count * WORD || text > bytes.Length)
            throw new InvalidDataException("Invalid handheld string table sections.");

        var decoded = new Dictionary<int, string>();
        try
        {
            var entries = Enumerable.Range(FIRST, count).Select(i => keys + i * KEY_ENTRY).ToDictionary(
                pair => BinaryPrimitives.ReadUInt32LittleEndian(bytes.Span[pair..]), ReadValue);
            return new(entries);
        }
        catch (ArgumentException e)
        {
            throw new InvalidDataException("Duplicate string table key.", e);
        }

        string ReadValue(int pair)
        {
            var index = _Int(bytes, pair + WORD);
            if (index < FIRST || index >= count)
                throw new InvalidDataException("String table key refers to an invalid string index.");

            var position = _Int(bytes, offsets + index * WORD);
            if (!decoded.TryGetValue(position, out var value))
            {
                value = _Decode(bytes.Span[text..], position);
                decoded.Add(position, value);
            }
            return value;
        }
    }

    public string Resolve(string? token, string fallback)
    {
        if (token is null || token.Length <= TOKEN_PREFIX || token[FIRST] != TOKEN_MARKER)
            return fallback;

        var hash = token.Skip(TOKEN_PREFIX).Aggregate(HASH_SEED, (value, ch) => unchecked(value * HASH_FACTOR + char.ToUpperInvariant(ch)));
        return _entries.GetValueOrDefault(hash, fallback);
    }

    private static int _Int(ReadOnlyMemory<byte> bytes, int offset) => BinaryPrimitives.ReadInt32LittleEndian(bytes.Span[offset..]);

    private static string _Decode(ReadOnlySpan<byte> pool, int position)
    {
        if (position < FIRST || position >= pool.Length || position > FIRST && pool[position - TERMINATOR_SIZE] != TERMINATOR)
            throw new InvalidDataException("String offset must point to the start of a string in the text pool.");

        var bytes = pool[position..];
        var length = bytes.IndexOf(TERMINATOR);
        if (length < FIRST)
            throw new InvalidDataException("Unterminated localized string.");

        try
        {
            return UTF8.GetString(bytes[..length]);
        }
        catch (DecoderFallbackException e)
        {
            throw new InvalidDataException("Invalid UTF-8 in localized string.", e);
        }
    }
}
