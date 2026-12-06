using System.Collections.Immutable;
using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Assets.WiiU;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryChaseTipImporter
{
    private const string SHOW = "UI:Functions:BRB_HUDManager:BRB_Tutorial_Show", HIDE = "UI:Functions:BRB_HUDManager:BRB_Tutorial_Hide";
    private const string TRIGGER = "entity:AreaTrigger", DELAY = "Time:Delay", ANY = "Logic:Any";
    private const string ENTER = "Enter", SEND = "send", IN = "in", OUT = "out", INPUTS = "Inputs", KEY = "Key", SECONDS = "delay";
    private const string GUID = "EntityGUID_64", ID = "EntityId", LOCALIZED = "@";
    private const float REACH = 8, NONE = 0;

    public static ImmutableArray<ChaseTip> Read(Stream mission, IEnumerable<RoadDefinition> roads) =>
        Read(new CryMissionScene(CryMissionDocument.Read(mission)), roads);

    internal static ImmutableArray<ChaseTip> Read(CryMissionScene scene, IEnumerable<RoadDefinition> roads)
    {
        var paths = roads.Select(road => road.Path).ToArray();
        return [.. CryFlowGraph.Read(scene).SelectMany(edges => edges
                .Where(edge => edge.Out == ENTER && edge.In == SEND && CryFlowGraph.Kind(edge.From) == TRIGGER && CryFlowGraph.Kind(edge.To) == SHOW)
                .SelectMany(show => _Tips(scene, edges, show)))
            .Where(tip => paths.Any(path => Vector3.Distance(path.At(path.NearestDistance(tip.Trigger.Position)).Position, tip.Trigger.Position) <= REACH))
            .OrderBy(tip => tip.Key, StringComparer.Ordinal).ThenBy(tip => tip.Trigger.Position.X).ThenBy(tip => tip.Trigger.Position.Y)];
    }

    private static IEnumerable<ChaseTip> _Tips(CryMissionScene scene, CryFlowEdge[] edges, CryFlowEdge show)
    {
        var key = (string?)show.To.Element(INPUTS)?.Attribute(KEY) is string text && text.StartsWith(LOCALIZED, StringComparison.Ordinal)
            && text.Length > LOCALIZED.Length ? text[LOCALIZED.Length..] : throw new InvalidDataException("Expected a localized tutorial key.");
        var hides = edges.Where(edge => edge.From == show.From && edge.Out == ENTER && edge.In == IN && CryFlowGraph.Kind(edge.To) == DELAY
                && _Hides(edges, edge.To))
            .Select(edge => (string?)edge.To.Element(INPUTS)?.Attribute(SECONDS) is string seconds ? CryCoordinates.Number(seconds) : float.NaN).ToArray();
        if (hides is not [var delay] || !float.IsFinite(delay) || delay <= NONE)
            throw new InvalidDataException($"Expected one hide delay for tutorial {key}.");

        var ticks = checked((int)MathF.Ceiling(delay * RoadChase.HERTZ));
        var trigger = scene.Find((string?)show.From.Attribute(GUID));
        return (string?)trigger?.Attribute(ID) is string id ? scene.Areas(id).Select(area => new ChaseTip(key, LyricStringTable.Id(key), area, ticks)) : [];
    }

    private static bool _Hides(CryFlowEdge[] edges, XElement delay) => edges.Any(edge => edge.From == delay && edge.Out == OUT
        && (CryFlowGraph.Kind(edge.To) == HIDE && edge.In == SEND
            || CryFlowGraph.Kind(edge.To) == ANY && edges.Any(next => next.From == edge.To && next.Out == OUT && next.In == SEND && CryFlowGraph.Kind(next.To) == HIDE)));
}
