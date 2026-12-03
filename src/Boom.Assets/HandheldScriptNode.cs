using System.Buffers.Binary;
using System.Collections.Immutable;

namespace Boom.Remake.Assets;

public sealed record HandheldScriptAttribute(uint Key, ImmutableArray<byte> Bytes, string? Text)
{
    private const int START = 0;

    public int ReadInt32(int offset = START) => BinaryPrimitives.ReadInt32LittleEndian(Bytes.AsSpan()[offset..]);
    public float ReadSingle(int offset = START) => BinaryPrimitives.ReadSingleLittleEndian(Bytes.AsSpan()[offset..]);
}

public sealed record HandheldScriptNode(uint Kind, ImmutableArray<HandheldScriptAttribute> Attributes, ImmutableArray<HandheldScriptNode> Children)
{
    public HandheldScriptAttribute? Attribute(string name)
    {
        var key = HandheldNameHash.Compute(name);
        return Attributes.FirstOrDefault(a => a.Key == key);
    }

    public IEnumerable<HandheldScriptNode> Descendants() => Children.SelectMany(c => c.Descendants().Prepend(c));
}
