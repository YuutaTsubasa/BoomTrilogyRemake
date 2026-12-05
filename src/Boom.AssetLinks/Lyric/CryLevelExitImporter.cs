using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryLevelExitImporter
{
    private const string LAUNCH = "BRB:Save:LaunchLevel", FILM = "Animations:PlayBinkFMV", TRIGGER = "entity:AreaTrigger", UPDATE = "Update";
    private const string ENTER = "Enter", INPUTS = "Inputs", LEVEL = "LevelName", SAVEPOINT = "SavepointNumber", VIDEO = "video";
    private const string GUID = "EntityGUID_64", NAME = "Name", ID = "EntityId", AREA = "Area", TARGETS = "Entities", ENTITY = "Entity", TARGET_ID = "Id";
    private const string MIN = "BoxMin", MAX = "BoxMax", CLASS = "EntityClass", CHECKPOINT = "brbCheckpoint", PROPERTIES = "Properties";
    private const int LEVEL_START = 0, SINGLE = 1, CHAIN = 8, NEXT = 1;
    private const string PROXIMITY = "entity:ProximityTrigger";
    private static readonly HashSet<string> PASS_THROUGH = [FILM, "Time:Delay", "Time:FrameDelay", "Logic:Once", "Logic:Any", "Image:ScreenFader", "Animations:PlaySequence"];
    private static readonly HashSet<string> CONTROLS = ["Disable", "Enable", "Reset", "Close", "Open", "Hide", "Show", "Stop", "Cancel", "Get", "Condition", "entityId"];
    private const string SPAWN = "SpawnPoint";
    private const string NUMBER = "i__checkpoint_num", OFFSET = "vector_CheckpointOffset", LOCAL = "b__offset_localspace", ON = "1";

    public static ImmutableArray<LevelExit> Read(Stream mission)
    {
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        return [.. CryFlowGraph.Read(scene).SelectMany(edges => edges.Where(edge => edge.In == UPDATE && CryFlowGraph.Kind(edge.To) == LAUNCH)
                .Select(launch => _Exit(edges, launch, scene)))
            .OfType<LevelExit>().OrderBy(exit => exit.Trigger, StringComparer.Ordinal)];
    }

    public static LevelArrival? Arrival(Stream mission, int savepoint) =>
        Arrivals(mission).Where(arrival => arrival.Savepoint == savepoint).ToArray() is [var arrival] ? arrival : null;

    public static ImmutableArray<LevelArrival> Arrivals(Stream mission)
    {
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        var checkpoints = scene.Entities.Where(node => (string?)node.Attribute(CLASS) == CHECKPOINT)
            .Select(node => (node, number: _Number(node.Element(PROPERTIES)?.Attribute(NUMBER))))
            .Where(checkpoint => checkpoint.number.HasValue).GroupBy(checkpoint => checkpoint.number!.Value)
            .Where(group => group.Count() == SINGLE).Select(group => _Arrival(group.Single().node, group.Key, scene)).ToArray();
        var start = checkpoints.Any(arrival => arrival.Savepoint == LEVEL_START) ? []
            : scene.Entities.Where(node => (string?)node.Attribute(CLASS) == SPAWN).Take(SINGLE).Select(node => _Arrival(node, LEVEL_START, scene));
        return [.. checkpoints.Concat(start).OrderBy(arrival => arrival.Savepoint)];
    }

    private static LevelArrival _Arrival(XElement node, int savepoint, CryMissionScene scene)
    {
        var properties = node.Element(PROPERTIES);
        var offset = (string?)properties?.Attribute(OFFSET) is {} vector ? CryCoordinates.Vector(vector) : Vector3.Zero;
        var world = scene.World(node);
        var forward = Vector3.TransformNormal(Vector3.UnitY, world);
        return new((string?)node.Attribute(NAME) ?? string.Empty, savepoint,
            (string?)properties?.Attribute(LOCAL) == ON ? Vector3.Transform(offset, world) : world.Translation + offset, MathF.Atan2(forward.X, forward.Y));
    }

    private static LevelExit? _Exit(CryFlowEdge[] edges, CryFlowEdge launch, CryMissionScene scene)
    {
        if (_Trace(edges, launch, null, CHAIN) is not var (enter, movie) || scene.Find((string?)enter.From.Attribute(GUID)) is not {} trigger
            || (string?)trigger.Attribute(ID) is not string id)
            return null;

        var inputs = launch.To.Element(INPUTS);
        var areas = CryFlowGraph.Kind(enter.From) == PROXIMITY ? [.. scene.Gate(trigger) is {} gate ? [gate] : Array.Empty<ChaseTrigger>()]
            : scene.Entities.Where(node => node.Element(AREA)?.Element(TARGETS)?.Elements(ENTITY).Any(target => (string?)target.Attribute(TARGET_ID) == id) == true)
                .Select(node => _Box(node, scene)).OfType<ChaseTrigger>().ToImmutableArray();
        return areas.IsEmpty || (string?)inputs?.Attribute(LEVEL) is not string level ? null
            : new((string?)trigger.Attribute(NAME) ?? id, areas, movie, level, _Savepoint(inputs.Attribute(SAVEPOINT), level));
    }

    private static (CryFlowEdge Enter, string? Movie)? _Trace(CryFlowEdge[] edges, CryFlowEdge edge, string? movie, int depth)
    {
        var kind = CryFlowGraph.Kind(edge.From);
        if ((kind == TRIGGER || kind == PROXIMITY) && edge.Out == ENTER)
            return (edge, movie);

        if (depth == LEVEL_START || kind is null || !PASS_THROUGH.Contains(kind))
            return null;

        var film = movie ?? (kind == FILM ? (string?)edge.From.Element(INPUTS)?.Attribute(VIDEO) : null);
        return edges.Where(source => source.To == edge.From && !CONTROLS.Contains(source.In))
            .Select(source => _Trace(edges, source, film, depth - NEXT)).FirstOrDefault(found => found.HasValue);
    }

    private static ChaseTrigger? _Box(XElement node, CryMissionScene scene)
    {
        var area = node.Element(AREA)!;
        if ((string?)area.Attribute(MIN) is not string min || (string?)area.Attribute(MAX) is not string max)
            return null;

        var world = scene.World(node);
        return new(world.Translation, Vector3.TransformNormal(Vector3.UnitX, world), Vector3.TransformNormal(Vector3.UnitY, world),
            Vector3.TransformNormal(Vector3.UnitZ, world), CryCoordinates.Vector(min), CryCoordinates.Vector(max));
    }

    private static int _Savepoint(XAttribute? attribute, string level)
    {
        if (attribute == null)
            return LEVEL_START;

        return _Number(attribute) ?? throw new InvalidDataException($"Invalid SavepointNumber '{attribute.Value}' for the launch of {level}.");
    }

    private static int? _Number(XAttribute? attribute) =>
        int.TryParse((string?)attribute, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;
}
