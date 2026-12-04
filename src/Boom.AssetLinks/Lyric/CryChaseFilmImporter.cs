using System.Globalization;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryChaseFilmImporter
{
    private sealed record Signal(XElement Trigger, int Delay);
    private const string FILM = "Animations:PlayBinkFMV", TRIGGER = "entity:ProximityTrigger", ONCE = "Logic:Once",
        ANY = "Logic:Any", FRAME_DELAY = "Time:FrameDelay", MUSIC = "Music:BrbMusicCue";
    private const string GUID = "EntityGUID_64", INPUTS = "Inputs", VIDEO = "video", CUE = "CueName", SECONDS = "delay";
    private const string PLAY = "Play", DONE = "Done", ENTER = "Enter", IN = "in", INPUT = "Input", OUT = "out", MUSIC_START = "Start_Music";
    private const int IMMEDIATE = 0, NEXT_TICK = 1;

    public static ChaseFilmCue Read(Stream mission, string movie)
    {
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        var graphs = CryFlowGraph.Read(scene);
        var cues = graphs.SelectMany(edges => edges.Where(edge => edge.In == PLAY && CryFlowGraph.Kind(edge.To) == FILM
            && (string?)edge.To.Element(INPUTS)?.Attribute(VIDEO) == movie).SelectMany(play =>
        {
            var music = edges.Where(edge => edge.From == play.To && edge.Out == DONE && edge.In == MUSIC_START && CryFlowGraph.Kind(edge.To) == MUSIC)
                .Select(edge => (string?)edge.To.Element(INPUTS)?.Attribute(CUE)).FirstOrDefault();
            var arrival = CryChaseArrival.Read(edges, play, scene);
            return _Signals(edges, play).Select(signal =>
            {
                var entity = scene.Find((string?)signal.Trigger.Attribute(GUID));
                var trigger = entity == null ? null : scene.Gate(entity);
                return trigger == null ? null : new ChaseFilmCue(movie, music, trigger, signal.Delay, arrival);
            }).OfType<ChaseFilmCue>();
        })).ToArray();
        return cues is [var cue] ? cue : throw new InvalidDataException($"Expected one opening chase trigger for {movie}.");
    }

    private static IEnumerable<Signal> _Signals(CryFlowEdge[] edges, CryFlowEdge play)
    {
        if (!play.Out.Equals(OUT, StringComparison.OrdinalIgnoreCase))
            return [];

        if (CryFlowGraph.Kind(play.From) == ONCE)
            return edges.Where(edge => edge.To == play.From && _Input(edge.In, INPUT) && _Enter(edge))
                .Select(edge => new Signal(edge.From, IMMEDIATE));

        if (CryFlowGraph.Kind(play.From) != ANY)
            return [];

        return edges.Where(edge => edge.To == play.From && _Input(edge.In, IN) && CryFlowGraph.Kind(edge.From) == FRAME_DELAY
            && edge.Out.Equals(OUT, StringComparison.OrdinalIgnoreCase)).SelectMany(delay =>
        {
            var seconds = delay.From.Element(INPUTS)?.Attribute(SECONDS) is {} value ? CryCoordinates.Number(value.Value) : IMMEDIATE;
            var ticks = Math.Max(NEXT_TICK, checked((int)MathF.Ceiling(seconds * RoadChase.HERTZ)));
            return edges.Where(edge => edge.To == delay.From && edge.In == IN && _Enter(edge)).Select(edge => new Signal(edge.From, ticks));
        });
    }

    private static bool _Input(string port, string prefix) => port.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
        && int.TryParse(port.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index > IMMEDIATE;

    private static bool _Enter(CryFlowEdge edge) => edge.Out == ENTER && CryFlowGraph.Kind(edge.From) == TRIGGER;
}
