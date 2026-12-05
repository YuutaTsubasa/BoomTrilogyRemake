using System.Buffers.Binary;
using System.Collections.Immutable;

namespace Boom.Remake.Assets;

public readonly record struct HandheldScriptAttribute(uint Key, ImmutableArray<byte> Bytes, string? Text)
{
    private const int START = 0, WORD = sizeof(uint);

    public int ReadInt32(int offset = START) => BinaryPrimitives.ReadInt32LittleEndian(_Word(offset));
    public float ReadSingle(int offset = START) => BinaryPrimitives.ReadSingleLittleEndian(_Word(offset));

    private ReadOnlySpan<byte> _Word(int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (offset > Bytes.Length - WORD)
            throw new InvalidDataException("The script attribute has too few bytes for this numeric component.");

        return Bytes.AsSpan(offset, WORD);
    }
}

public readonly record struct HandheldScriptNode(uint Kind, ImmutableArray<HandheldScriptAttribute> Attributes, ImmutableArray<HandheldScriptNode> Children)
{
    public HandheldScriptAttribute? Attribute(string name)
    {
        var key = HandheldNameHash.Compute(name);
        return Attributes.Where(a => a.Key == key).Select(a => (HandheldScriptAttribute?)a).FirstOrDefault();
    }

    public IEnumerable<HandheldScriptNode> Descendants() => Children.SelectMany(c => c.Descendants().Prepend(c));
}
