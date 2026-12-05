using System.Numerics;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryOpeningImporter
{
    private readonly record struct Intro(string Movie, string? Music, Vector3 Destination);
    private const string GUID = "EntityGUID_64", ENTITY_ID = "EntityId", INPUTS = "Inputs", VIDEO = "video", CUE = "CueName";
    private const string ALL = "Logic:All", READY = "UI:Events:BRB_MainMenu:BRB_GameReady", FILM = "Animations:PlayBinkFMV";
    private const string PLAYER = "BRB:GetBRBPlayer", TELEPORT = "BRB:BeamPlayer", TAG = "entity:TagPoint", MUSIC = "Music:BrbMusicCue";
    private const string TRIGGER = "entity:ProximityTrigger", PLAYER_ROAD = "BRB:PlayerRoad", ROAD = "road_Road";
    private const string ENTER = "Enter", PLAY = "Play", DONE = "Done", BEAM = "Beam", POSITION = "Position", ENABLE = "Enable";

    public static ChaseOpening Read(Stream mission)
    {
        var document = CryMissionDocument.Read(mission);
        var scene = new CryMissionScene(document);
        var graphs = CryFlowGraph.Read(scene);
        var triggers = scene.SpawnTriggers().ToHashSet();
        var intros = graphs.Select(graph => _Intro(graph, scene, triggers)).OfType<Intro>().ToArray();
        if (intros is not [var intro])
            throw new InvalidDataException("Expected one opening movie linked to the player spawn.");

        var roads = graphs.SelectMany(edges => edges).Where(edge => _RoadSwitch(edge) && scene.Find((string?)edge.From.Attribute(GUID)) is {} entity
            && scene.Gate(entity)?.Contains(intro.Destination) == true).Select(edge => (string?)edge.To.Element(INPUTS)?.Attribute(ROAD))
            .OfType<string>().Distinct(StringComparer.Ordinal).ToArray();
        return roads is [var road] ? new(intro.Movie, intro.Music, road, intro.Destination)
            : throw new InvalidDataException("Expected one chase road at the movie destination.");
    }

    private static bool _RoadSwitch(CryFlowEdge edge) => CryFlowGraph.Kind(edge.From) == TRIGGER && edge.Out == ENTER
        && CryFlowGraph.Kind(edge.To) == PLAYER_ROAD && edge.In == ENABLE;

    private static Intro? _Intro(CryFlowEdge[] edges, CryMissionScene scene, HashSet<string> triggers)
    {
        var gates = edges.Where(edge => edge.Out == ENTER && CryFlowGraph.Kind(edge.To) == ALL
                && scene.Find((string?)edge.From.Attribute(GUID))?.Attribute(ENTITY_ID) is {} id && triggers.Contains(id.Value))
            .Select(edge => edge.To).ToHashSet();
        var ready = edges.Where(edge => CryFlowGraph.Kind(edge.From) == READY && gates.Contains(edge.To)).Select(edge => edge.To).ToHashSet();
        var movie = edges.Where(edge => ready.Contains(edge.From) && CryFlowGraph.Kind(edge.To) == FILM && edge.In == PLAY).Select(edge => edge.To).FirstOrDefault();
        if ((string?)movie?.Element(INPUTS)?.Attribute(VIDEO) is not string name)
            return null;

        var done = edges.Where(edge => edge.From == movie && edge.Out == DONE).Select(edge => edge.To).ToArray();
        var music = (string?)done.FirstOrDefault(node => CryFlowGraph.Kind(node) == MUSIC)?.Element(INPUTS)?.Attribute(CUE);
        var player = done.FirstOrDefault(node => CryFlowGraph.Kind(node) == PLAYER);
        var beam = edges.Where(edge => edge.From == player && CryFlowGraph.Kind(edge.To) == TELEPORT && edge.In == BEAM).Select(edge => edge.To).FirstOrDefault();
        var tag = edges.Where(edge => edge.To == beam && CryFlowGraph.Kind(edge.From) == TAG && edge.In == POSITION).Select(edge => edge.From).FirstOrDefault();
        return scene.Find((string?)tag?.Attribute(GUID)) is {} point ? new(name, music, scene.World(point).Translation) : null;
    }
}
