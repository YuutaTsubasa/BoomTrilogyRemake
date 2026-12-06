using System.Text.Json.Serialization;
using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Engine.Lyric;

[method: JsonConstructor]
public readonly record struct ChaseRing(string Name, Vector3 Position);

public sealed class ChaseRings
{
    private const float REACH = 1.8f;
    public ImmutableArray<ChaseRing> Items { get; }

    public ChaseRings(ImmutableArray<ChaseRing> items)
    {
        if (items.IsDefault || items.Any(ring => string.IsNullOrWhiteSpace(ring.Name)
            || !float.IsFinite(ring.Position.X) || !float.IsFinite(ring.Position.Y) || !float.IsFinite(ring.Position.Z))
            || items.Select(ring => ring.Name).Distinct(StringComparer.Ordinal).Count() != items.Length)
            throw new InvalidDataException("Expected uniquely named chase rings with finite positions.");

        Items = items;
    }

    public ImmutableSortedSet<string> Collect(Vector3 feet, ImmutableSortedSet<string> collected) => collected.Union(
        Items.Where(ring => Vector3.DistanceSquared(ring.Position, feet) <= REACH * REACH).Select(ring => ring.Name));

    public static ChaseRings Read(Stream input) => JsonSerializer.Deserialize(input, LyricJsonContext.CONFIGURED.ChaseRings)
        ?? throw new InvalidDataException("Missing chase ring layout.");

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, LyricJsonContext.CONFIGURED.ChaseRings);
}
