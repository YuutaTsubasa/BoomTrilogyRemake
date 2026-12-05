using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryLaunchPadImporter
{
    private const string CLASS = "EntityClass", NAME = "Name", ROAD_PAD = "brbJumpPadRoad", PROPERTIES = "Properties";
    private const string ACTIVE = "bActive", HIT = "bHitTarget", FORCED = "bForceTrajectory", ARCH = "bArchLaunch", INTERRUPT = "bAllowInterrupt";
    private const string LINKS = "EntityLinks", LINK = "Link", TARGET = "TargetId", AREA = "Area", MIN = "BoxMin", MAX = "BoxMax";
    private const string SPEED = "fSpeed", DURATION = "fLaunchDuration", ON = "1", OFF = "0";
    private const float DEFAULT_SPEED = 25, DEFAULT_DURATION = 0, RING_RADIUS = 2.25f, HALF_DEPTH = 1, RIDER_RADIUS = .34f;
    private static readonly Vector3 ROAD_BOUNDS = new(RING_RADIUS, RING_RADIUS, HALF_DEPTH + RIDER_RADIUS);

    public static ChaseLaunchPad Read(Stream mission, string name)
    {
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        var matches = scene.Entities.Where(entity => (string?)entity.Attribute(CLASS) == ROAD_PAD && (string?)entity.Attribute(NAME) == name).ToArray();
        if (matches is not [var entity] || entity.Element(PROPERTIES) is not {} props || !_ForcedArc(props))
            throw new InvalidDataException($"Expected one active, forced, uninterrupted arc launch named {name}.");

        var link = entity.Element(LINKS)?.Element(LINK);
        var target = scene.ById((string?)link?.Attribute(TARGET)) ?? throw new InvalidDataException($"Missing launch target for {name}.");
        var transform = scene.World(entity);
        var area = entity.Element(AREA);
        var min = area == null ? -ROAD_BOUNDS : _Bound(area, MIN);
        var max = area == null ? ROAD_BOUNDS : _Bound(area, MAX);
        return new(transform.Translation, Vector3.TransformNormal(Vector3.UnitX, transform), Vector3.TransformNormal(Vector3.UnitY, transform),
            Vector3.TransformNormal(Vector3.UnitZ, transform), min, max, scene.World(target).Translation,
            props.Attribute(SPEED) is {} speed ? CryCoordinates.Number(speed.Value) : DEFAULT_SPEED,
            props.Attribute(DURATION) is {} duration ? CryCoordinates.Number(duration.Value) : DEFAULT_DURATION);
    }

    private static Vector3 _Bound(XElement area, string key) => area.Attribute(key) is {} value
        ? CryCoordinates.Vector(value.Value) : throw new InvalidDataException($"Launch area is missing {key}.");

    private static bool _ForcedArc(XElement props) => (string?)props.Attribute(ACTIVE) != OFF && (string?)props.Attribute(HIT) == ON
        && (string?)props.Attribute(FORCED) == ON && (string?)props.Attribute(ARCH) == ON && (string?)props.Attribute(INTERRUPT) != ON;
}
