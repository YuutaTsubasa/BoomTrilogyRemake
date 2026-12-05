using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Text;
using System.Text.Unicode;

namespace Boom.Remake.Assets;

public static class HandheldScriptReader
{
    private readonly record struct Node(uint Kind, (uint Key, int Address)[] Attributes, Node[] Children);
    private readonly record struct Value(ImmutableArray<byte> Bytes, string? Text);
    private const int HEADER = 20, VERSION_SLOT = 4, PLATFORM = 8, SIZE = 12, ROOT_COUNT = 16, VERSION = 4;
    private const int NODE_BYTES = 24, PARENT = 8, COUNTS = 12, CHILD_TABLE = 16, ATTRIBUTE_TABLE = 20;
    private const int WORD = sizeof(uint), SHORT = sizeof(ushort), PAIR = sizeof(uint) + sizeof(int);
    private const int FIRST = 0, NEXT = 1, MAX_DEPTH = 256;
    private const byte FREE = 0, RESERVED = 1, TERMINATOR = 0;
    private static readonly byte[] MAGIC = "XMLB"u8.ToArray(), PLATFORM_TAG = "N3DS"u8.ToArray();

    public static ImmutableArray<HandheldScriptNode> Read(ReadOnlyMemory<byte> bytes)
    {
        var alignedSize = (bytes.Length + (long)WORD - NEXT) / WORD * WORD;
        if (bytes.Length < HEADER || !bytes.Span.StartsWith(MAGIC) || !bytes.Span[PLATFORM..].StartsWith(PLATFORM_TAG)
            || Int(VERSION_SLOT) != VERSION || Int(SIZE) != alignedSize)
            throw new InvalidDataException("Expected a version 4 handheld XMLB document.");

        var count = Int(ROOT_COUNT);
        if (count < FIRST || count > (bytes.Length - HEADER) / WORD)
            throw new InvalidDataException("Invalid root index length.");

        var occupied = new byte[(int)(alignedSize / WORD)];
        var starts = new SortedSet<int> { bytes.Length };
        var addresses = new HashSet<int>();
        Reserve(FIRST, HEADER + count * WORD);
        var roots = Enumerable.Range(FIRST, count).Select(i => Parse(Int(HEADER + i * WORD), FIRST, FIRST)).ToArray();
        var extents = starts.Zip(starts.Skip(NEXT)).ToDictionary(pair => pair.First, pair => pair.Second - pair.First);
        var values = addresses.ToDictionary(address => address, Decode);
        return roots.Select(Materialize).ToImmutableArray();

        int Int(int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes.Span[at..]);
        uint Key(int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.Span[at..]);
        int Count(int at) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.Span[at..]);

        void Reserve(int start, int length)
        {
            _CheckAligned(start, length, bytes.Length);
            if (length == FIRST)
                return;

            var slots = occupied.AsSpan(start / WORD, length / WORD);
            if (slots.Contains(RESERVED))
                throw new InvalidDataException("Overlapping script structures or repeated node reference.");

            slots.Fill(RESERVED);
            starts.Add(start);
        }

        Node Parse(int at, int parent, int depth)
        {
            Reserve(at, NODE_BYTES);
            if (depth > MAX_DEPTH || Int(at + PARENT) != parent)
                throw new InvalidDataException("Invalid script parent or nesting depth.");

            var children = Int(at + CHILD_TABLE);
            var attributes = Int(at + ATTRIBUTE_TABLE);
            var childCount = Count(at + COUNTS);
            var attributeCount = Count(at + COUNTS + SHORT);
            Reserve(children, childCount * WORD);
            Reserve(attributes, attributeCount * PAIR);
            var pairs = Enumerable.Range(FIRST, attributeCount).Select(i =>
            {
                var slot = attributes + i * PAIR;
                var address = _AttributeAddress(Int(slot + WORD), bytes.Length);
                starts.Add(address);
                addresses.Add(address);
                return (Key(slot), address);
            }).ToArray();
            var nested = Enumerable.Range(FIRST, childCount).Select(i => Parse(Int(children + i * WORD), at, depth + NEXT)).ToArray();
            return new(Key(at), pairs, nested);
        }

        Value Decode(int address)
        {
            if (occupied[address / WORD] != FREE)
                throw new InvalidDataException("Script attribute points into a structural section.");

            var data = bytes.Span.Slice(address, extents[address]);
            return new(ImmutableArray.Create(data), _Text(data));
        }

        HandheldScriptNode Materialize(Node node) => new(node.Kind, node.Attributes.Select(a =>
        {
            var value = values[a.Address];
            return new HandheldScriptAttribute(a.Key, value.Bytes, value.Text);
        }).ToImmutableArray(), node.Children.Select(Materialize).ToImmutableArray());
    }

    private static void _CheckAligned(int start, int length, int size)
    {
        if (start < FIRST || start > size - length || start % WORD != FIRST)
            throw new InvalidDataException("Script structure lies outside its aligned section.");
    }

    private static int _AttributeAddress(int address, int size)
    {
        if (address < HEADER || address >= size || address % WORD != FIRST)
            throw new InvalidDataException("Invalid script attribute address.");

        return address;
    }

    private static string? _Text(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length <= WORD)
            return null;

        var tail = bytes[WORD..];
        var end = tail.IndexOf(TERMINATOR);
        if (end <= FIRST || !Utf8.IsValid(tail[..end]))
            return null;

        var candidate = Encoding.UTF8.GetString(tail[..end]);
        return HandheldNameHash.Compute(candidate) == BinaryPrimitives.ReadUInt32LittleEndian(bytes) ? candidate : null;
    }
}
