using System.Numerics;
using Boom.Remake.Engine;

namespace Boom.Remake.Assets.Handheld;

internal readonly record struct CrystalBeachLayout(Vector3 Spawn, Vector3 Exit, PlanarPassage[] Passages, HandheldGeometryInstance[] Rings, PlanarCheckpoint[] Checkpoints,
    PlanarFloorSpring[] FloorSprings)
{
    private const string POINT = "PNTC", POINT_HEADER = "PNTH", INSTANCE = "GINS", HEADER = "GINH", TAG = "TAG2";
    private const string START = "Spawn_Player_Default", MAP = "Map", EXIT = "map exit";
    private const string RING = "INST_GoldRing";
    private const string POST = "INST_CheckPointA", MARKER = "Spawn_PlayerCP";
    private const uint TELEPORTER = 0xbac3712b, LEVEL = 0xa327b03e, DESTINATION = 0xc475d2e6;
    private const float REACH = 2.4f, BODY_CENTER = .85f;

    internal static CrystalBeachLayout Read(ReadOnlyMemory<byte> archive, CrystalFloorSpringPrefab spring)
    {
        var directory = new HandheldArchiveDirectory(archive);
        var world = directory.World().ToLookup(chunk => chunk.Tag);
        var markers = world[POINT].Select(chunk => Instance(chunk, POINT_HEADER)).Where(marker => marker.Placed)
            .ToLookup(marker => marker.Name, marker => marker.Local.Translation, StringComparer.OrdinalIgnoreCase);
        var placed = world[INSTANCE].Select(chunk => (Chunk: chunk, Item: Instance(chunk, HEADER))).Where(p => p.Item.Placed).ToArray();
        var doors = placed.SelectMany(p => directory.Children(p.Chunk).Where(c => c.Tag == TAG).Select(Payload)
            .Select(tag => (Position: p.Item.Local.Translation, Level: HandheldStageTag.ReadText(tag, TELEPORTER, LEVEL),
                Target: HandheldStageTag.ReadText(tag, TELEPORTER, DESTINATION)))).ToArray();
        var exit = _One(doors.Where(door => door.Level == MAP).Select(door => door.Position), EXIT);
        var links = doors.Where(door => string.IsNullOrEmpty(door.Level) && !string.IsNullOrEmpty(door.Target)).Select(door =>
        {
            var dest = _One(markers[door.Target!], door.Target!);
            return new PlanarPassage(Reach(door.Position), new(dest.X, dest.Y), EntranceDepth: door.Position.Z, DestinationDepth: dest.Z);
        }).ToArray();
        var rings = placed.Where(p => p.Item.Name.StartsWith(RING, StringComparison.OrdinalIgnoreCase)).Select(p => p.Item).ToArray();
        if (rings.Select(r => r.Name).Distinct(StringComparer.Ordinal).Count() != rings.Length)
            throw new InvalidDataException("Duplicate handheld ring placement name.");

        var checkpoints = placed.Where(p => p.Item.Name.StartsWith(POST, StringComparison.OrdinalIgnoreCase)).Select(p =>
        {
            var item = p.Item;
            var name = MARKER + item.Name[POST.Length..];
            var spawn = _One(markers[name], name);
            var post = item.Local.Translation;
            return new PlanarCheckpoint(Reach(post), new(spawn.X, spawn.Y), new(item.Name, post.Z, spawn.Z));
        }).ToArray();
        var boards = placed.Where(p => CrystalSpringPlacement.Supported(p.Item.Definition, spring.Definition))
            .SelectMany(p => directory.Children(p.Chunk).Where(c => c.Tag == TAG)
                .Select(c => CrystalSpringPlacement.Read(p.Item, Payload(c))).OfType<CrystalSpringPlacement>());
        var springs = CrystalSpringPlacement.FloorSprings(boards, spring);
        return new(_One(markers[START], START), exit, links, rings, checkpoints, springs);

        ReadOnlyMemory<byte> Payload(HandheldChunkRegion chunk) => archive.Slice((int)chunk.Offset, (int)chunk.Bytes);
        HandheldGeometryInstance Instance(HandheldChunkRegion chunk, string tag) => HandheldGeometryInstance.Read(Payload(directory.Child(chunk, tag)).Span);
    }

    internal static PlanarTriggerBounds Reach(Vector3 prop)
    {
        var center = new Vector2(prop.X, prop.Y - BODY_CENTER);
        return new(center - new Vector2(REACH), center + new Vector2(REACH));
    }

    private static Vector3 _One(IEnumerable<Vector3> positions, string name) => positions.ToArray() is [var point]
        ? point : throw new InvalidDataException($"Expected one placed Beach01 {name}.");
}
