using System.Collections.Immutable;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryBattleImporter
{
    private const string DONE = "Done", OUT = "out", IN = "in", ALL = "Logic:All", TIMER = "Time:Delay", ACTIVATE = "Activate";
    private const string GROUP = "entity:BrbSpawnController", GUID = "EntityGUID_64", ID = "EntityId", INPUTS = "Inputs", SECONDS = "delay";
    private const string PROPS = "Properties", MULTIPLAYER = "b_MultiplayerOnly", ON = "1", FILM = "Animations:PlayBinkFMV";
    private const string PLAY = "Play", VIDEO = "video", MUSIC = "Music:BrbMusicCue", START = "Start_Music", CUE = "CueName";
    private const int FIRST_GATE_PORT = 1, FIRST_TIMER_TICK = 1, IMMEDIATE = 0, UNIQUE_PROBE = 2;
    private const string GROUP_ROLE = "reinforcement group", GATE_ROLE = "controller completion gate", TIMER_ROLE = "battle clear timer";
    private const string FILM_ROLE = "battle clear film", MUSIC_ROLE = "battle clear music";

    public static ArenaBattlePlan Read(Stream mission, string movie)
    {
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        var (edges, opening) = CryArenaImporter.Opening(scene, movie);
        var controllers = opening.Enemies.Select(enemy => enemy.Id.Controller).ToHashSet();
        var done = edges.Where(edge => edge.Out == DONE && CryFlowGraph.Kind(edge.From) == GROUP).Select(edge => edge.From).Distinct()
            .Select(node => (Node: node, Id: (int?)scene.Find((string?)node.Attribute(GUID))?.Attribute(ID)))
            .Where(source => source.Id is int id && controllers.Contains(id)).ToArray();
        if (!controllers.SetEquals(done.Select(source => source.Id!.Value)))
            throw new InvalidDataException("An opening controller has no completion signal.");

        var first = _All(edges, done.Select(source => source.Node).ToHashSet());
        var next = _One(_Targets(edges, first, OUT, GROUP, ACTIVATE), GROUP_ROLE);
        var entity = scene.Find((string?)next.Attribute(GUID)) ?? throw new InvalidDataException("Missing reinforcement controller.");
        if ((string?)entity.Element(PROPS)?.Attribute(MULTIPLAYER) == ON)
            throw new InvalidDataException("Expected a single-player reinforcement controller.");

        var spawns = CryArenaImporter.Group(entity, IMMEDIATE, scene).ToImmutableArray();
        var skipped = _Targets(edges, next, DONE, GROUP, ACTIVATE).ToArray();
        if (skipped.Any(node => (string?)scene.Find((string?)node.Attribute(GUID))?.Element(PROPS)?.Attribute(MULTIPLAYER) != ON))
            throw new InvalidDataException("Unsupported extra single-player battle group.");

        var end = _All(edges, skipped.Append(next).ToHashSet());
        var timer = _One(_Targets(edges, end, OUT, TIMER, IN), TIMER_ROLE);
        var film = _One(_Targets(edges, timer, OUT, FILM, PLAY), FILM_ROLE);
        var music = _One(_Targets(edges, film, DONE, MUSIC, START), MUSIC_ROLE);
        var seconds = CryCoordinates.Number(_Input(timer, SECONDS));
        var delay = Math.Max(FIRST_TIMER_TICK, checked((int)MathF.Ceiling(seconds * RoadChase.HERTZ)));
        return new(opening, new(spawns), delay, _Input(film, VIDEO), _Input(music, CUE));
    }

    private static XElement _All(CryFlowEdge[] edges, HashSet<XElement> sources)
    {
        var gates = edges.Where(edge => sources.Contains(edge.From) && edge.Out == DONE && CryFlowGraph.Kind(edge.To) == ALL)
            .Select(edge => edge.To).Distinct();
        return _One(gates.Where(gate =>
        {
            var incoming = edges.Where(edge => edge.To == gate).ToArray();
            return incoming.All(edge => edge.Out == DONE && edge.In.StartsWith(IN, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(edge.In.AsSpan(IN.Length), out var index) && index >= FIRST_GATE_PORT)
                && incoming.Select(edge => edge.In).Distinct(StringComparer.OrdinalIgnoreCase).Count() == incoming.Length
                && sources.SetEquals(incoming.Select(edge => edge.From));
        }), GATE_ROLE);
    }

    private static IEnumerable<XElement> _Targets(CryFlowEdge[] edges, XElement from, string output, string kind, string input) =>
        edges.Where(edge => edge.From == from && edge.Out.Equals(output, StringComparison.OrdinalIgnoreCase)
            && CryFlowGraph.Kind(edge.To) == kind && edge.In == input).Select(edge => edge.To).Distinct();

    private static XElement _One(IEnumerable<XElement> nodes, string role) => nodes.Take(UNIQUE_PROBE).ToArray() is [var match]
        ? match : throw new InvalidDataException($"Expected one {role}.");

    private static string _Input(XElement node, string key) => (string?)node.Element(INPUTS)?.Attribute(key)
        ?? throw new InvalidDataException($"Missing battle input {key}.");
}
