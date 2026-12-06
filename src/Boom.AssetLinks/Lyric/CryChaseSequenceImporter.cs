using System.Collections.Immutable;
using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryChaseSequenceImporter
{
    private const string PLAY = "Animations:PlaySequence", ONCE = "Logic:Once", PROXIMITY = "entity:ProximityTrigger";
    private const string TRIGGER = "Trigger", OUT = "Out", INPUT = "Input", ENTER = "Enter", INPUTS = "Inputs", FILE = "seq_Sequence_File";
    private const string GUID = "EntityGUID_64", SEQUENCE = "Sequence", NAME = "Name", NODE = "Node", TRACK = "Track", PARAMETER = "ParamId";
    private const string POSITION = "1", SUBTRACK = "NewSubTrack", KEY = "Key", VALUE = "value", ENTITY = "EntityGUID";
    private const string PLACE = "Pos", PARENT = "ParentId";
    private const char COMMA = ',';
    private const int NONE = 0, AXES = 3, X = 0, Y = 1, Z = 2, TIME = 0, AMOUNT = 1, PAIR = 2;

    public static ChaseSequence Read(Stream mission, Stream movies, string name) =>
        Read(new CryMissionScene(CryMissionDocument.Read(mission)), CryMissionDocument.Read(movies), name);

    internal static ChaseSequence Read(CryMissionScene scene, XDocument movies, string name)
    {
        var triggers = CryFlowGraph.Read(scene).SelectMany(edges => edges
                .Where(edge => edge.In == TRIGGER && edge.Out == OUT && CryFlowGraph.Kind(edge.To) == PLAY && CryFlowGraph.Kind(edge.From) == ONCE
                    && (string?)edge.To.Element(INPUTS)?.Attribute(FILE) == name)
                .SelectMany(play => edges.Where(edge => edge.To == play.From && edge.In.StartsWith(INPUT, StringComparison.Ordinal) && edge.Out == ENTER
                    && CryFlowGraph.Kind(edge.From) == PROXIMITY)))
            .Select(edge => scene.Find((string?)edge.From.Attribute(GUID)) is {} entity ? scene.Gate(entity) : null).OfType<ChaseTrigger>().ToArray();
        if (triggers is not [var trigger])
            throw new InvalidDataException($"Expected one proximity trigger for sequence {name}.");

        var sequence = movies.Descendants(SEQUENCE).Where(item => (string?)item.Attribute(NAME) == name).ToArray() is [var only] ? only
            : throw new InvalidDataException($"Expected one TrackView sequence {name}.");
        return new(name, trigger, [.. sequence.Descendants(NODE).Select(node => _Track(scene, node)).OfType<ChaseSequenceTrack>()]);
    }

    private static ChaseSequenceTrack? _Track(CryMissionScene scene, XElement node)
    {
        var axes = node.Elements(TRACK).FirstOrDefault(track => (string?)track.Attribute(PARAMETER) == POSITION)?.Elements(SUBTRACK).ToArray();
        if (axes is not { Length: AXES } || !axes.Any(axis => axis.Elements(KEY).Any()) || scene.Find((string?)node.Attribute(ENTITY)) is not {} entity)
            return null;

        var keys = axes.Select(axis => axis.Elements(KEY).Select(key => _Pair((string?)key.Attribute(VALUE))).ToArray()).ToArray();
        var rest = entity.Attribute(PLACE) is {} place ? CryCoordinates.Vector(place.Value) : Vector3.Zero;
        var resting = new[] { rest.X, rest.Y, rest.Z };
        var parent = scene.ById((string?)entity.Attribute(PARENT)) is {} owner ? scene.World(owner) : Matrix4x4.Identity;
        var times = keys.SelectMany(axis => axis.Select(key => key.Time)).Distinct().Order().ToArray();
        return new((string?)entity.Attribute(NAME) ?? throw new InvalidDataException("Unnamed sequence entity."), [.. times.Select(time =>
        {
            var local = new Vector3(_At(keys[X], time, resting[X]), _At(keys[Y], time, resting[Y]), _At(keys[Z], time, resting[Z]));
            return new ChaseSequenceKey(time, Vector3.TransformNormal(local - rest, parent));
        })]);
    }

    private static float _At((float Time, float Value)[] keys, float time, float rest)
    {
        if (keys.Length == NONE)
            return rest;

        var after = keys.FirstOrDefault(key => key.Time >= time, keys[^AMOUNT]);
        var before = keys.LastOrDefault(key => key.Time <= time, keys[TIME]);
        return after.Time <= before.Time ? after.Value : float.Lerp(before.Value, after.Value, (time - before.Time) / (after.Time - before.Time));
    }

    private static (float Time, float Value) _Pair(string? text) => text?.Split(COMMA) is { Length: PAIR } pair
        ? (CryCoordinates.Number(pair[TIME]), CryCoordinates.Number(pair[AMOUNT]))
        : throw new InvalidDataException("Expected a TrackView key as time,value.");
}
