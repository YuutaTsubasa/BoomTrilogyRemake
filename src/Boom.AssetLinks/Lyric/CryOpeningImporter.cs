using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryOpeningImporter
{
    private sealed record Edge(XElement From, string Out, XElement To, string In);
    private sealed record Intro(string Movie, string? Music, Vector3 Destination);
    private const string GRAPH = "FlowGraph", ENABLED = "enabled", ON = "1", NODES = "Nodes", NODE = "Node", ID = "Id";
    private const string EDGES = "Edges", EDGE = "Edge", FROM = "nodeOut", TO = "nodeIn", OUT = "portOut", IN = "portIn";
    private const string CLASS = "Class", GUID = "EntityGUID_64", ENTITY_ID = "EntityId", INPUTS = "Inputs", VIDEO = "video", CUE = "CueName";
    private const string ALL = "Logic:All", READY = "UI:Events:BRB_MainMenu:BRB_GameReady", FILM = "Animations:PlayBinkFMV";
    private const string PLAYER = "BRB:GetBRBPlayer", TELEPORT = "BRB:BeamPlayer", TAG = "entity:TagPoint", MUSIC = "Music:BrbMusicCue";
    private const string TRIGGER = "entity:ProximityTrigger", PLAYER_ROAD = "BRB:PlayerRoad", ROAD = "road_Road";
    private const string ENTER = "Enter", PLAY = "Play", DONE = "Done", BEAM = "Beam", POSITION = "Position", ENABLE = "Enable";

    public static ChaseOpening Read(Stream mission)
    {
        var document = CryMissionDocument.Read(mission);
        try
        {
            var scene = new CryMissionScene(document);
            var graphs = scene.Entities.Select(entity => entity.Element(GRAPH))
                .Where(graph => (string?)graph?.Attribute(ENABLED) == ON).Select(graph => _Edges(graph!)).ToArray();
            var triggers = scene.SpawnTriggers().ToHashSet();
            var intros = graphs.Select(graph => _Intro(graph, scene, triggers)).OfType<Intro>().ToArray();
            if (intros is not [var intro])
                throw new InvalidDataException("Expected one opening movie linked to the player spawn.");

            var roads = graphs.SelectMany(edges => edges).Where(edge => _Kind(edge.From) == TRIGGER && edge.Out == ENTER
                && _Kind(edge.To) == PLAYER_ROAD && edge.In == ENABLE && scene.Find((string?)edge.From.Attribute(GUID)) is {} entity
                && scene.InsideGate(entity, intro.Destination)).Select(edge => (string?)edge.To.Element(INPUTS)?.Attribute(ROAD))
                .OfType<string>().Distinct(StringComparer.Ordinal).ToArray();
            return roads is [var road] ? new(intro.Movie, intro.Music, road, intro.Destination)
                : throw new InvalidDataException("Expected one chase road at the movie destination.");
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException("Duplicate identifiers in opening mission data.", ex);
        }
    }

    private static Intro? _Intro(Edge[] edges, CryMissionScene scene, HashSet<string> triggers)
    {
        var gates = edges.Where(edge => edge.Out == ENTER && _Kind(edge.To) == ALL
                && scene.Find((string?)edge.From.Attribute(GUID))?.Attribute(ENTITY_ID) is {} id && triggers.Contains(id.Value))
            .Select(edge => edge.To).ToHashSet();
        var ready = edges.Where(edge => _Kind(edge.From) == READY && gates.Contains(edge.To)).Select(edge => edge.To).ToHashSet();
        var movie = edges.FirstOrDefault(edge => ready.Contains(edge.From) && _Kind(edge.To) == FILM && edge.In == PLAY)?.To;
        if ((string?)movie?.Element(INPUTS)?.Attribute(VIDEO) is not string name)
            return null;

        var done = edges.Where(edge => edge.From == movie && edge.Out == DONE).Select(edge => edge.To).ToArray();
        var music = (string?)done.FirstOrDefault(node => _Kind(node) == MUSIC)?.Element(INPUTS)?.Attribute(CUE);
        var player = done.FirstOrDefault(node => _Kind(node) == PLAYER);
        var beam = edges.FirstOrDefault(edge => edge.From == player && _Kind(edge.To) == TELEPORT && edge.In == BEAM)?.To;
        var tag = edges.FirstOrDefault(edge => edge.To == beam && _Kind(edge.From) == TAG && edge.In == POSITION)?.From;
        return scene.Find((string?)tag?.Attribute(GUID)) is {} point ? new(name, music, scene.World(point).Translation) : null;
    }

    private static Edge[] _Edges(XElement graph)
    {
        var nodes = (graph.Element(NODES)?.Elements(NODE) ?? []).ToDictionary(node => _Required(node, ID));
        return (graph.Element(EDGES)?.Elements(EDGE) ?? []).Where(edge => (string?)edge.Attribute(ENABLED) == ON)
            .Select(edge => new Edge(Resolve(edge, FROM), _Required(edge, OUT), Resolve(edge, TO), _Required(edge, IN))).ToArray();

        XElement Resolve(XElement edge, string key) => nodes.TryGetValue(_Required(edge, key), out var node)
            ? node : throw new InvalidDataException("Opening edge points to a missing node.");
    }

    private static string? _Kind(XElement node) => (string?)node.Attribute(CLASS);

    private static string _Required(XElement node, string key) => (string?)node.Attribute(key)
        ?? throw new InvalidDataException($"Missing {key} in opening mission data.");
}
