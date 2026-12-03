using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Boom.Remake.Assets.Lyric;

public static class CryMissionDocument
{
    private sealed class Cursor(ReadOnlyMemory<byte> data)
    {
        private int _offset;
        public int Remaining => data.Length - _offset;

        public ReadOnlyMemory<byte> Take(int count)
        {
            if (count < START || count > Remaining)
                throw new InvalidDataException("Truncated packed XML node.");

            var result = data.Slice(_offset, count);
            _offset += count;
            return result;
        }

        public int Number()
        {
            var tail = data.Span[_offset..];
            var end = tail.IndexOfAnyInRange(byte.MinValue, (byte)LAST_DIGIT);
            if (end < START)
                throw new InvalidDataException("Unterminated packed XML integer.");

            var bytes = Take(end + NEXT);
            return Enumerable.Range(START, bytes.Length).Aggregate(START, (number, index) =>
                number <= int.MaxValue / RADIX ? number * RADIX + bytes.Span[index] % RADIX
                    : throw new InvalidDataException("Packed XML integer overflows a node length."));
        }

        public string Text()
        {
            var size = data.Span[_offset..].IndexOf(TERMINATOR);
            if (size < START)
                throw new InvalidDataException("Unterminated packed XML string.");

            var text = UTF8.GetString(Take(size).Span);
            Take(NEXT);
            return text;
        }
    }

    private const int START = 0, NEXT = 1, RADIX = 128, LAST_DIGIT = RADIX - NEXT, MAX_DEPTH = 256;
    private const byte TERMINATOR = 0;
    private static readonly byte[] SIGNATURE = "pbxml\0"u8.ToArray();
    private static readonly UTF8Encoding UTF8 = new(false, true);

    public static XDocument Read(Stream input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.CanSeek)
        {
            var start = input.Position;
            Span<byte> prefix = stackalloc byte[SIGNATURE.Length];
            var count = input.ReadAtLeast(prefix, prefix.Length, throwOnEndOfStream: false);
            input.Position = start;
            if (!prefix[..count].SequenceEqual(SIGNATURE))
                return XDocument.Load(input);
        }

        using var source = new MemoryStream();
        input.CopyTo(source);
        var data = source.GetBuffer().AsMemory(START, checked((int)source.Length));
        if (!data.Span.StartsWith(SIGNATURE))
        {
            source.Position = START;
            return XDocument.Load(source);
        }

        try
        {
            return new(_Node(data[SIGNATURE.Length..], START));
        }
        catch (Exception ex) when (ex is ArgumentException or XmlException or InvalidOperationException)
        {
            throw new InvalidDataException("Invalid packed XML name, attribute or text.", ex);
        }
    }

    private static XElement _Node(ReadOnlyMemory<byte> data, int depth)
    {
        if (depth > MAX_DEPTH)
            throw new InvalidDataException("Packed XML nesting limit exceeded.");

        var cursor = new Cursor(data);
        var children = cursor.Number();
        var attributes = cursor.Number();
        var node = new XElement(cursor.Text());
        node.Add(Enumerable.Range(START, attributes).Select(_ => new XAttribute(cursor.Text(), cursor.Text())));
        var text = cursor.Text();
        if (text.Length > START)
            node.Add(new XText(text));

        node.Add(Enumerable.Range(START, children).Select(_ =>
        {
            var offset = cursor.Number();
            return _Node(cursor.Take(offset == START ? cursor.Remaining : offset), depth + NEXT);
        }));
        return cursor.Remaining == START ? node : throw new InvalidDataException("Invalid packed XML sibling offset.");
    }
}
