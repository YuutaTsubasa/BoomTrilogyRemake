using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryLevelExitImporter
{
    private const string LAUNCH = "BRB:Save:LaunchLevel", FILM = "Animations:PlayBinkFMV", TRIGGER = "entity:AreaTrigger", UPDATE = "Update", DONE = "Done";
    private const string PLAY = "Play", ENTER = "Enter", INPUTS = "Inputs", LEVEL = "LevelName", SAVEPOINT = "SavepointNumber", VIDEO = "video";
    private const string GUID = "EntityGUID_64", NAME = "Name", ID = "EntityId", AREA = "Area", TARGETS = "Entities", ENTITY = "Entity", TARGET_ID = "Id";
    private const string MIN = "BoxMin", MAX = "BoxMax", CLASS = "EntityClass", CHECKPOINT = "brbCheckpoint", PROPERTIES = "Properties";
    private const int LEVEL_START = 0;
    private const string NUMBER = "i__checkpoint_num", OFFSET = "vector_CheckpointOffset", LOCAL = "b__offset_localspace", ON = "1";

    public static ImmutableArray<LevelExit> Read(Stream mission)
    {
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        return [.. CryFlowGraph.Read(scene).SelectMany(edges => edges.Where(edge => edge.In == UPDATE && CryFlowGraph.Kind(edge.To) == LAUNCH)
                .Select(launch => _Exit(edges, launch, scene)))
            .OfType<LevelExit>().OrderBy(exit => exit.Trigger, StringComparer.Ordinal)];
    }

    public static LevelArrival? Arrival(Stream mission, int savepoint)
    {
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        if (scene.Entities.Where(node => (string?)node.Attribute(CLASS) == CHECKPOINT && _Number(node.Element(PROPERTIES)?.Attribute(NUMBER)) == savepoint)
                .ToArray() is not [var checkpoint])
            return null;

        var properties = checkpoint.Element(PROPERTIES)!;
        var offset = (string?)properties.Attribute(OFFSET) is {} vector ? CryCoordinates.Vector(vector) : Vector3.Zero;
        var world = scene.World(checkpoint);
        var forward = Vector3.TransformNormal(Vector3.UnitY, world);
        return new((string?)checkpoint.Attribute(NAME) ?? string.Empty, savepoint,
            (string?)properties.Attribute(LOCAL) == ON ? Vector3.Transform(offset, world) : world.Translation + offset, MathF.Atan2(forward.X, forward.Y));
    }

    private static LevelExit? _Exit(CryFlowEdge[] edges, CryFlowEdge launch, CryMissionScene scene)
    {
        var film = launch.Out == DONE && CryFlowGraph.Kind(launch.From) == FILM ? launch.From : null;
        var enters = film == null ? [launch] : edges.Where(edge => edge.To == film && edge.In == PLAY).ToArray();
        if (enters is not [var enter] || enter.Out != ENTER || CryFlowGraph.Kind(enter.From) != TRIGGER
            || scene.Find((string?)enter.From.Attribute(GUID)) is not {} trigger || (string?)trigger.Attribute(ID) is not string id)
            return null;

        var inputs = launch.To.Element(INPUTS);
        var areas = scene.Entities.Where(node => node.Element(AREA)?.Element(TARGETS)?.Elements(ENTITY).Any(target => (string?)target.Attribute(TARGET_ID) == id) == true)
            .Select(node => _Box(node, scene)).OfType<ChaseTrigger>().ToImmutableArray();
        return areas.IsEmpty || (string?)inputs?.Attribute(LEVEL) is not string level ? null
            : new((string?)trigger.Attribute(NAME) ?? id, areas, (string?)film?.Element(INPUTS)?.Attribute(VIDEO), level, _Savepoint(inputs.Attribute(SAVEPOINT), level));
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
