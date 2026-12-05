using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryArenaImporter
{
    private const string FADED = "FadedOut", TIMER = "Time:Delay", ANY = "Logic:Any", CONTROLLER = "entity:BrbSpawnController";
    private const string IN = "in", OUT = "out", ACTIVATE = "Activate", GUID = "EntityGUID_64", INPUTS = "Inputs", SECONDS = "delay";
    private const string PROPS = "Properties", LINKS = "EntityLinks", LINK = "Link", TARGET = "TargetId", ID = "EntityId";
    private const string CLASS = "EntityClass", POINT = "BrbSpawnPoint", TYPE = "es_EnemyType", MULTIPLAYER = "b_MultiplayerOnly";
    private const string WAVE = "i_SpawnWave", COUNT = "i_SpawnCount", SPAWN_DELAY = "f_SpawnDelay", ON = "1";
    private const int NO_DELAY = 0, FIRST_TICK = 1, FIRST_GATE = 1, DEFAULT_WAVE = 0, SINGLE_ENEMY = 1;
    private const int EMPTY_GROUP = 0, FIRST_INDEX = 0, POINT_CAPACITY = 65536;

    public static ArenaSpawnPlan Read(Stream mission, string movie)
    {
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        return Opening(scene, movie).Plan;
    }

    internal static (CryFlowEdge[] Edges, ArenaSpawnPlan Plan) Opening(CryMissionScene scene, string movie)
    {
        var plans = CryFlowGraph.Read(scene).SelectMany(edges => CryFlowGraph.Plays(edges, movie).Select(play =>
        {
            var fade = CryChaseArrival.Fade(edges, play);
            var timers = edges.Where(edge => edge.From == fade && edge.Out == FADED && CryFlowGraph.Kind(edge.To) == TIMER && edge.In == IN);
            return (Edges: edges, Spawns: timers.SelectMany(timer => _Spawns(edges, timer.To, scene)).ToImmutableArray());
        })).Where(plan => !plan.Spawns.IsEmpty).ToArray();
        return plans is [var plan] ? (plan.Edges, new(plan.Spawns)) : throw new InvalidDataException($"Expected one combat activation sequence after {movie}.");
    }

    private static IEnumerable<ArenaSpawn> _Spawns(CryFlowEdge[] edges, XElement timer, CryMissionScene scene)
    {
        var delay = timer.Element(INPUTS)?.Attribute(SECONDS) is {} seconds ? CryCoordinates.Number(seconds.Value) : NO_DELAY;
        var activation = Math.Max(FIRST_TICK, checked((int)MathF.Ceiling(delay * RoadChase.HERTZ)));
        var gates = edges.Where(edge => edge.From == timer && edge.Out == OUT && CryFlowGraph.Kind(edge.To) == ANY && _GateInput(edge.In))
            .Select(edge => edge.To).ToHashSet();
        var groups = edges.Where(edge => gates.Contains(edge.From) && edge.Out.Equals(OUT, StringComparison.OrdinalIgnoreCase)
            && edge.In == ACTIVATE && CryFlowGraph.Kind(edge.To) == CONTROLLER)
            .Select(edge => scene.Find((string?)edge.To.Attribute(GUID))
                ?? throw new InvalidDataException("Missing opening arena spawn controller.")).Distinct();
        return groups.Where(entity => (string?)entity.Element(PROPS)?.Attribute(MULTIPLAYER) != ON)
            .SelectMany(controller => Group(controller, activation, scene));
    }

    internal static IEnumerable<ArenaSpawn> Group(XElement controller, int activation, CryMissionScene scene)
    {
        var id = _Integer(controller, ID);
        var delay = controller.Element(PROPS)?.Attribute(SPAWN_DELAY) is {} seconds ? CryCoordinates.Number(seconds.Value) : NO_DELAY;
        var spacing = Math.Max(NO_DELAY, checked((int)MathF.Round(delay * RoadChase.HERTZ)));
        var points = (controller.Element(LINKS)?.Elements(LINK) ?? []).Select(link => scene.ById((string?)link.Attribute(TARGET))
            ?? throw new InvalidDataException("Missing opening arena spawn link.")).Where(node => (string?)node.Attribute(CLASS) == POINT);
        return points.SelectMany(point =>
        {
            var source = _Integer(point, ID);
            var props = point.Element(PROPS) ?? throw new InvalidDataException("Missing arena spawn properties.");
            var kind = (string?)props.Attribute(TYPE) ?? throw new InvalidDataException("Missing arena enemy type.");
            var wave = _Integer(props, WAVE, DEFAULT_WAVE);
            var count = _Integer(props, COUNT, SINGLE_ENEMY);
            if (count < EMPTY_GROUP || count > POINT_CAPACITY)
                throw new InvalidDataException("Spawn count exceeds the range for a single point.");

            var placement = scene.World(point);
            var direction = Vector3.TransformNormal(Vector3.UnitY, placement);
            var heading = MathF.Atan2(direction.X, direction.Y);
            return Enumerable.Range(FIRST_INDEX, count).Select(index =>
                new ArenaSpawn(new(id, source, index), kind, placement.Translation, heading, wave, activation, NO_DELAY));
        }).Select((spawn, index) => spawn with { DelayTicks = checked(index * spacing) });
    }

    private static int _Integer(XElement element, string key, int? fallback = null)
    {
        if (element.Attribute(key) is not {} raw)
            return fallback ?? throw new InvalidDataException($"Missing arena property {key}.");

        return int.TryParse(raw.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value : throw new InvalidDataException($"Invalid arena integer in {key}.");
    }

    private static bool _GateInput(string port) => port.StartsWith(IN, StringComparison.OrdinalIgnoreCase)
        && int.TryParse(port.AsSpan(IN.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index >= FIRST_GATE;
}
