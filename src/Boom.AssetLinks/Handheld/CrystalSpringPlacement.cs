using System.Collections.Immutable;
using System.Numerics;
using Boom.Remake.Engine;

namespace Boom.Remake.Assets.Handheld;

internal readonly record struct CrystalSpringPlacement(HandheldGeometryInstance Item, float Impulse, string? Target)
{
    private const uint SPRING = 0x28b62326, TARGET = 0x93116591;
    private const int FIRST = 0;
    private static readonly uint IMPULSE = HandheldNameHash.Compute("Impulse"), WALL = HandheldNameHash.Compute("STATIC_SpringWallA"),
        ROLLER = HandheldNameHash.Compute("STATIC_SpeedRoller");

    internal static bool Supported(uint definition, uint floor) => definition == floor || definition == WALL || definition == ROLLER;

    internal static CrystalSpringPlacement? Read(HandheldGeometryInstance item, ReadOnlyMemory<byte> tag) =>
        HandheldStageTag.ReadUInt32(tag, SPRING, IMPULSE) is {} bits
            ? new(item, BitConverter.UInt32BitsToSingle(bits), HandheldStageTag.ReadText(tag, SPRING, TARGET)) : null;

    internal static PlanarFloorSpring[] FloorSprings(IEnumerable<CrystalSpringPlacement> placements, CrystalFloorSpringPrefab prefab)
    {
        var boards = placements.ToLookup(p => p.Item.Name, StringComparer.Ordinal);
        return boards.SelectMany(group => group).Where(p => p.Item.Definition == prefab.Definition)
            .Select(p => prefab.Place(p, string.IsNullOrEmpty(p.Target) ? null : p._Path(boards))).ToArray();
    }

    private PlanarSpringPath _Path(ILookup<string, CrystalSpringPlacement> boards)
    {
        var current = this;
        var visited = new HashSet<string>(StringComparer.Ordinal) { Item.Name };
        var legs = Enumerable.Range(FIRST, boards.Count).TakeWhile(_ => !string.IsNullOrEmpty(current.Target)).Select(_ =>
        {
            var target = current.Target!;
            if (!visited.Add(target) || boards[target].ToArray() is not [var next])
                throw new InvalidDataException($"Invalid Beach01 spring link to {target}.");

            if (!float.IsFinite(current.Impulse) || current.Impulse <= FIRST)
                throw new InvalidDataException($"Invalid Beach01 impulse on {current.Item.Name}.");

            var point = next.Item.Local.Translation;
            var leg = new PlanarSpringLeg(new(point.X, point.Y), point.Z, current.Impulse);
            current = next;
            return leg;
        }).ToImmutableArray();
        if (current.Item.Definition != ROLLER || !string.IsNullOrEmpty(current.Target) || !float.IsFinite(current.Impulse) || current.Impulse <= FIRST)
            throw new InvalidDataException("Expected a terminal Beach01 speed roller.");

        var forward = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, current.Item.Local));
        var velocity = new Vector2(forward.X, forward.Y) * current.Impulse;
        if (!float.IsFinite(velocity.X) || !float.IsFinite(velocity.Y))
            throw new InvalidDataException("Invalid Beach01 speed roller direction.");

        return new(legs, velocity);
    }
}
