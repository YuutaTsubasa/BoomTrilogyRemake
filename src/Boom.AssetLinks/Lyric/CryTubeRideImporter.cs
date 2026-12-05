using System.Numerics;
using System.Collections.Immutable;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryTubeRideImporter
{
    private const string CLASS = "EntityClass", TUBE = "BrbTubeRide", NAME = "Name", ID = "EntityId", PROPERTIES = "Properties";
    private const string SPEED = "fSpeed", SPLINE = "spline_Path", JUMP = "bJumpToEnter", OBJECT = "Object", TYPE = "Type", SMOOTH_PATH = "SmoothPath";
    private const string POINTS = "Points", POINT = "Point", POSITION = "Pos", ON = "1";
    private const int SEGMENT = 2, FIRST_POINT = 0, PREVIOUS = 1;
    private const float STOPPED = 0f;

    public static ImmutableArray<TubeRide> Read(Stream mission)
    {
        var document = CryMissionDocument.Read(mission);
        var scene = new CryMissionScene(document);
        var linked = CryCheckpointImporter.LinkedAreas(scene);
        var paths = document.Descendants(OBJECT).Where(node => (string?)node.Attribute(TYPE) == SMOOTH_PATH && node.Attribute(NAME) != null)
            .ToLookup(node => (string)node.Attribute(NAME)!, StringComparer.Ordinal);
        return [.. scene.Entities.Where(node => (string?)node.Attribute(CLASS) == TUBE)
            .Select(node => _Tube(node, scene, linked[(string?)node.Attribute(ID) ?? string.Empty], paths))
            .Where(tube => !tube.Entries.IsEmpty).OrderBy(tube => tube.Name, StringComparer.Ordinal)];
    }

    private static TubeRide _Tube(XElement node, CryMissionScene scene, IEnumerable<XElement> areas, ILookup<string, XElement> paths)
    {
        var name = (string?)node.Attribute(NAME) ?? throw new InvalidDataException("Unnamed tube ride.");
        var properties = node.Element(PROPERTIES) ?? throw new InvalidDataException($"Tube ride without properties: {name}");
        var spline = (string?)properties.Attribute(SPLINE) ?? throw new InvalidDataException($"Tube ride without a spline: {name}");
        var path = paths[spline].ToArray() is [var smooth]
            ? smooth.Element(SMOOTH_PATH)?.Element(POINTS)?.Elements(POINT)
                .Select(point => CryCoordinates.Vector((string?)point.Attribute(POSITION) ?? throw new InvalidDataException($"Spline point without a position: {spline}")))
                .ToImmutableArray() ?? []
            : throw new InvalidDataException($"Expected one smooth path named {spline}.");
        ImmutableArray<Vector3> points = [.. path.Where((point, index) => index == FIRST_POINT || point != path[index - PREVIOUS])];
        var speed = (string?)properties.Attribute(SPEED) is {} value ? CryCoordinates.Number(value) : TubeRide.DEFAULT_SPEED;
        var entries = areas.Prepend(node).Distinct().Select(area => CryCheckpointImporter.Volume(area, scene)).OfType<CheckpointVolume>().ToImmutableArray();
        return points.Length < SEGMENT || !float.IsFinite(speed) || speed <= STOPPED
            ? throw new InvalidDataException($"Tube ride needs a path of two points and a positive speed: {name}")
            : new(name, entries, points, speed, (string?)properties.Attribute(JUMP) == ON);
    }
}
