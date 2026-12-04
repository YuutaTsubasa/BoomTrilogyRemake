using System.Xml.Linq;

namespace Boom.Remake.Assets.Lyric;

internal readonly record struct CryFlowEdge(XElement From, string Out, XElement To, string In);

internal static class CryFlowGraph
{
    private const string GRAPH = "FlowGraph", ENABLED = "enabled", ON = "1", NODES = "Nodes", NODE = "Node", ID = "Id";
    private const string EDGES = "Edges", EDGE = "Edge", FROM = "nodeOut", TO = "nodeIn", OUT = "portOut", IN = "portIn", CLASS = "Class";
    private const string FILM = "Animations:PlayBinkFMV", PLAY = "Play", INPUTS = "Inputs", VIDEO = "video";

    public static CryFlowEdge[][] Read(CryMissionScene scene) => scene.Entities.Select(entity => entity.Element(GRAPH))
        .Where(graph => (string?)graph?.Attribute(ENABLED) == ON).Select(graph => _Edges(graph!)).ToArray();

    public static string? Kind(XElement node) => (string?)node.Attribute(CLASS);

    public static IEnumerable<CryFlowEdge> Plays(CryFlowEdge[] edges, string movie) => edges.Where(edge =>
        edge.In == PLAY && Kind(edge.To) == FILM && (string?)edge.To.Element(INPUTS)?.Attribute(VIDEO) == movie);

    private static CryFlowEdge[] _Edges(XElement graph)
    {
        var nodes = CryIdentifiers.Index(graph.Element(NODES)?.Elements(NODE) ?? [], ID, StringComparer.Ordinal);
        return (graph.Element(EDGES)?.Elements(EDGE) ?? []).Where(edge => (string?)edge.Attribute(ENABLED) == ON)
            .Select(edge => new CryFlowEdge(Resolve(edge, FROM), _Required(edge, OUT), Resolve(edge, TO), _Required(edge, IN))).ToArray();

        XElement Resolve(XElement edge, string key) => nodes.TryGetValue(_Required(edge, key), out var node)
            ? node : throw new InvalidDataException("Mission edge points to a missing node.");
    }

    private static string _Required(XElement node, string key) => (string?)node.Attribute(key)
        ?? throw new InvalidDataException($"Missing {key} in mission data.");
}
