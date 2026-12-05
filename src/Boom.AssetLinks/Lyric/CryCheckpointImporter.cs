using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryCheckpointImporter
{
    private const string CLASS = "EntityClass", CHECKPOINT = "brbCheckpoint", NAME = "Name", ID = "EntityId", ENTITY = "Entity";
    private const string PROPERTIES = "Properties", NUMBER = "i__checkpoint_num", OFFSET = "vector_CheckpointOffset", LOCAL = "b__offset_localspace";
    private const string AREA = "Area", TARGETS = "Entities", TARGET_ID = "Id", CENTER = "SphereCenter", RADIUS = "SphereRadius";
    private const string MIN = "BoxMin", MAX = "BoxMax", ON = "1";
    private const float NO_RADIUS = 0;

    public static ImmutableArray<LevelCheckpoint> Read(Stream mission)
    {
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        var linked = LinkedAreas(scene);
        return [.. scene.Entities.Where(node => (string?)node.Attribute(CLASS) == CHECKPOINT)
            .Select(node => _Checkpoint(node, scene, linked[(string?)node.Attribute(ID) ?? string.Empty]))
            .Where(checkpoint => !checkpoint.Volumes.IsEmpty).OrderBy(checkpoint => checkpoint.Number)];
    }

    internal static ILookup<string, XElement> LinkedAreas(CryMissionScene scene) => scene.Entities.Where(node => node.Element(AREA) != null)
        .SelectMany(area => (area.Element(AREA)!.Element(TARGETS)?.Elements(ENTITY) ?? [])
            .Select(target => ((string?)target.Attribute(TARGET_ID), area)))
        .Where(link => link.Item1 != null).ToLookup(link => link.Item1!, link => link.area, StringComparer.Ordinal);

    private static LevelCheckpoint _Checkpoint(XElement node, CryMissionScene scene, IEnumerable<XElement> areas)
    {
        var properties = node.Element(PROPERTIES) ?? throw new InvalidDataException("Checkpoint without properties.");
        var name = (string?)node.Attribute(NAME) ?? throw new InvalidDataException("Unnamed checkpoint.");
        var number = (string?)properties.Attribute(NUMBER) is {} text ? int.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture)
            : throw new InvalidDataException($"Checkpoint without a number: {name}");
        var offset = (string?)properties.Attribute(OFFSET) is {} vector ? CryCoordinates.Vector(vector) : Vector3.Zero;
        var world = scene.World(node);
        var spawn = (string?)properties.Attribute(LOCAL) == ON ? Vector3.Transform(offset, world) : world.Translation + offset;
        var forward = Vector3.TransformNormal(Vector3.UnitY, world);
        var volumes = areas.Prepend(node).Distinct().Select(area => Volume(area, scene)).OfType<CheckpointVolume>().ToImmutableArray();
        return new(name, number, spawn, MathF.Atan2(forward.X, forward.Y), volumes);
    }

    internal static CheckpointVolume? Volume(XElement entity, CryMissionScene scene)
    {
        if (entity.Element(AREA) is not {} area)
            return null;

        var world = scene.World(entity);
        if ((string?)area.Attribute(RADIUS) is {} radius && CryCoordinates.Number(radius) is var size and > NO_RADIUS)
        {
            var center = (string?)area.Attribute(CENTER) is {} local ? CryCoordinates.Vector(local) : Vector3.Zero;
            return new(Vector3.Transform(center, world), size);
        }

        if ((string?)area.Attribute(MIN) is not {} min || (string?)area.Attribute(MAX) is not {} max)
            return null;

        return new(world.Translation, NO_RADIUS, new(world.Translation, Vector3.TransformNormal(Vector3.UnitX, world),
            Vector3.TransformNormal(Vector3.UnitY, world), Vector3.TransformNormal(Vector3.UnitZ, world),
            CryCoordinates.Vector(min), CryCoordinates.Vector(max)));
    }
}
