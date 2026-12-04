using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

internal static class CryChaseArrival
{
    private const string FADE = "Image:ScreenFader", OUT = "FadeOut", FADED = "FadedOut", SELECT = "BRB:SelectCharacters";
    private const string DONE = "Done", UPDATE = "Update", PLAYER = "BRB:GetBRBPlayer", BEAM = "BRB:BeamPlayer", TELEPORT = "Beam";
    private const string TAG = "entity:TagPoint", POSITION = "Position", GUID = "EntityGUID_64", INPUTS = "Inputs";
    private const string LEAD_PLAYER = "0", SECONDS = "FadeOutTime";
    private const int NEXT_TICK = 1;
    private const float INSTANT = 0;

    public static ChaseArrival? Read(CryFlowEdge[] edges, CryFlowEdge play, CryMissionScene scene)
    {
        var fade = Fade(edges, play);
        var cast = edges.Where(edge => edge.From == fade && edge.Out == FADED && CryFlowGraph.Kind(edge.To) == SELECT && edge.In == UPDATE).Select(edge => edge.To).FirstOrDefault();
        if (cast == null)
            return null;

        var players = edges.Where(edge => edge.From == cast && edge.Out == DONE && CryFlowGraph.Kind(edge.To) == PLAYER
            && edge.In.Equals(UPDATE, StringComparison.OrdinalIgnoreCase)).Select(edge => edge.To).ToHashSet();
        var beams = edges.Where(edge => players.Contains(edge.From) && CryFlowGraph.Kind(edge.To) == BEAM && edge.In == TELEPORT
            && (string?)cast.Element(INPUTS)?.Attribute(edge.Out) == LEAD_PLAYER).ToArray();
        if (beams is not [var beam])
            throw new InvalidDataException("Expected one teleport for the selected lead character.");

        var tag = edges.Where(edge => edge.To == beam.To && edge.In == POSITION && CryFlowGraph.Kind(edge.From) == TAG).Select(edge => edge.From).FirstOrDefault();
        var destination = scene.Find((string?)tag?.Attribute(GUID)) ?? throw new InvalidDataException("Missing opening arena destination.");
        var placement = scene.World(destination);
        var forward = Vector3.TransformNormal(Vector3.UnitY, placement);
        var seconds = fade?.Element(INPUTS)?.Attribute(SECONDS) is {} time ? CryCoordinates.Number(time.Value) : INSTANT;
        var ticks = Math.Max(NEXT_TICK, checked((int)MathF.Ceiling(seconds * RoadChase.HERTZ)));
        return new(beam.Out, placement.Translation, MathF.Atan2(forward.X, forward.Y), ticks);
    }

    public static XElement? Fade(CryFlowEdge[] edges, CryFlowEdge play) => edges.Where(edge => edge.From == play.From
        && edge.Out == play.Out && CryFlowGraph.Kind(edge.To) == FADE && edge.In == OUT).Select(edge => edge.To).FirstOrDefault();
}
