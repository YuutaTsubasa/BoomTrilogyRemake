using System.Collections.Immutable;
using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryChaseCameraImporter
{
    private const string TRIGGER = "entity:ProximityTrigger", ROAD_AIM = "BRBCamera:RoadCamAdjust", TETHER = "BRBCamera:SetTether";
    private const string SCREEN_CENTER = "BRBCamera:SetScreenCenter", FIXED = "BRBCamera:FixedCamera", FILM = "Animations:PlayBinkFMV";
    private const string ENTER = "Enter", SET = "Set", ENABLE = "Enable", DISABLE = "Disable", DONE = "Done";
    private const string GUID = "EntityGUID_64", INPUTS = "Inputs", VIDEO = "video", NAME = "Name", FOV = "FOV", ON = "1";
    private const string ANGLE = "Angle", PITCH = "Pitch", CENTER = "Center", WORLD = "WorldAngle", HOLD = "HoldRoadCam", STRAIGHT = "Straight";
    private const string TRANSITION = "TransitionTime", TETHER_INPUT = "Tether", LIMIT_YAW = "LimitYaw", LIMIT_PITCH = "LimitPitch";
    private const string NO_NUMBER = "0";
    private const int NONE = 0, ONE = 1;

    public static ChaseCameraPlan Read(Stream mission, string openingMovie)
    {
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        var graphs = CryFlowGraph.Read(scene).Where(edges => CryFlowGraph.Plays(edges, openingMovie).Any()).ToArray();
        if (graphs is not [var graph])
            throw new InvalidDataException($"Expected one flow graph that plays the opening movie {openingMovie}.");

        var film = CryFlowGraph.Plays(graph, openingMovie).First().To;
        var start = _After(graph, film, DONE).ToArray();
        var aim = start.Where(edge => CryFlowGraph.Kind(edge.To) == ROAD_AIM && edge.In == SET).Select(edge => _Aim(edge.To)).ToArray();
        var tether = _Numbers(start, TETHER, TETHER_INPUT);
        if (aim is not [var startAim] || tether is not [var startTether])
            throw new InvalidDataException($"Expected one road camera and one tether after {openingMovie}.");

        var cues = graph.Where(edge => edge.Out == ENTER && CryFlowGraph.Kind(edge.From) == TRIGGER).GroupBy(edge => edge.From)
            .Select(group => _Cue(group.Key, group.ToArray(), scene)).OfType<ChaseCameraCue>()
            .OrderBy(cue => cue.Name, StringComparer.Ordinal).ToImmutableArray();
        return new(startAim, startTether, cues);
    }

    private static CryFlowEdge[] _After(CryFlowEdge[] graph, XElement film, string port)
    {
        var first = graph.Where(edge => edge.From == film && edge.Out == port && CryFlowGraph.Kind(edge.To) != FILM).ToArray();
        var targets = first.Select(edge => edge.To).ToHashSet();
        var reached = _Reach(graph, targets, targets);
        return [.. first, .. graph.Where(edge => reached.Contains(edge.From) && CryFlowGraph.Kind(edge.To) != FILM)];
    }

    private static HashSet<XElement> _Reach(CryFlowEdge[] graph, HashSet<XElement> seen, HashSet<XElement> frontier)
    {
        var next = graph.Where(edge => frontier.Contains(edge.From) && CryFlowGraph.Kind(edge.To) != FILM && !seen.Contains(edge.To))
            .Select(edge => edge.To).ToHashSet();
        return next.Count == NONE ? seen : _Reach(graph, [.. seen, .. next], next);
    }

    private static ChaseCameraCue? _Cue(XElement node, CryFlowEdge[] edges, CryMissionScene scene)
    {
        var entity = scene.Find((string?)node.Attribute(GUID));
        if (entity == null || scene.Gate(entity) is not {} trigger)
            return null;

        var aims = edges.Where(edge => CryFlowGraph.Kind(edge.To) == ROAD_AIM && edge.In == SET).Select(edge => _Aim(edge.To)).ToArray();
        var tethers = _Numbers(edges, TETHER, TETHER_INPUT);
        var centers = _Numbers(edges, SCREEN_CENTER, CENTER);
        var shots = edges.Where(edge => CryFlowGraph.Kind(edge.To) == FIXED && edge.In == ENABLE).Select(edge => _Shot(edge.To, scene)).ToArray();
        var releases = edges.Where(edge => CryFlowGraph.Kind(edge.To) == FIXED && edge.In == DISABLE).Select(edge => _Shot(edge.To, scene).Name).ToArray();
        if (aims.Length > ONE || tethers.Length > ONE || centers.Length > ONE || shots.Length > ONE || releases.Length > ONE)
            throw new InvalidDataException($"Camera trigger {entity.Attribute(NAME)?.Value} sets the same camera value twice.");

        return aims.Length + tethers.Length + centers.Length + shots.Length + releases.Length == NONE ? null
            : new((string?)entity.Attribute(NAME) ?? throw new InvalidDataException("Unnamed camera trigger."), trigger,
                aims is [var aim] ? aim : null, tethers is [var tether] ? tether : null, centers is [var center] ? center : null,
                shots is [var shot] ? shot : null, releases is [var release] ? release : null);
    }

    private static float[] _Numbers(CryFlowEdge[] edges, string kind, string input) =>
        edges.Where(edge => CryFlowGraph.Kind(edge.To) == kind && edge.In == ENABLE).Select(edge => _Number(edge.To, input)).ToArray();

    private static RoadCameraAim _Aim(XElement node) => new(_Number(node, ANGLE), _Number(node, PITCH), _Number(node, CENTER),
        _Flag(node, WORLD), _Flag(node, HOLD), _Flag(node, STRAIGHT), _Number(node, TRANSITION));

    private static FixedCameraShot _Shot(XElement node, CryMissionScene scene)
    {
        var camera = scene.Find((string?)node.Attribute(GUID)) ?? throw new InvalidDataException("Fixed camera node without a camera.");
        var world = scene.World(camera);
        var fov = (string?)camera.Attribute(FOV) is {} text ? CryCoordinates.Number(text) : throw new InvalidDataException("Camera without a field of view.");
        return new((string?)camera.Attribute(NAME) ?? throw new InvalidDataException("Unnamed fixed camera."), world.Translation,
            Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitY, world)), Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, world)),
            fov, _Number(node, LIMIT_YAW), _Number(node, LIMIT_PITCH));
    }

    private static float _Number(XElement node, string input) => CryCoordinates.Number((string?)node.Element(INPUTS)?.Attribute(input) ?? NO_NUMBER);

    private static bool _Flag(XElement node, string input) => (string?)node.Element(INPUTS)?.Attribute(input) == ON;
}
