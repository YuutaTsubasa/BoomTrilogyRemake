using System.Numerics;
using System.Xml.Linq;

namespace Boom.Remake.Assets.Lyric;

internal static class CryChaseResume
{
    private const string DONE = "Done", ANY = "Logic:Any", ANY_IN = "in", ANY_OUT = "out", SELECT = "BRB:SelectCharacters", UPDATE = "Update";
    private const string GET_POSITION = "Entity:GetPos", GET = "Get", POSITION_OUT = "Pos", BEAM = "BRB:BeamPlayer", POSITION_IN = "Position";
    private const string GUID = "EntityGUID_64";

    public static Vector3? Read(CryFlowEdge[] edges, CryFlowEdge play, CryMissionScene scene)
    {
        var finished = edges.Where(edge => edge.From == play.To && edge.Out == DONE).ToArray();
        var relayed = finished.Where(edge => CryFlowGraph.Kind(edge.To) == ANY && edge.In.StartsWith(ANY_IN, StringComparison.OrdinalIgnoreCase))
            .SelectMany(any => edges.Where(edge => edge.From == any.To && edge.Out == ANY_OUT));
        var casts = finished.Concat(relayed).Where(edge => CryFlowGraph.Kind(edge.To) == SELECT && edge.In == UPDATE).Select(edge => edge.To).ToHashSet();
        var sources = edges.Where(edge => casts.Contains(edge.From) && edge.Out == DONE && CryFlowGraph.Kind(edge.To) == GET_POSITION && edge.In == GET)
            .Select(edge => edge.To).Where(source => edges.Any(edge => edge.From == source && edge.Out == POSITION_OUT
                && CryFlowGraph.Kind(edge.To) == BEAM && edge.In == POSITION_IN)).Distinct().ToArray();
        if (sources is [])
            return null;

        if (sources is not [var source])
            throw new InvalidDataException("Expected one place to beam the heroes after the movie.");

        var target = scene.Find((string?)source.Attribute(GUID)) ?? throw new InvalidDataException("Missing the beam target after the movie.");
        return scene.World(target).Translation;
    }
}
