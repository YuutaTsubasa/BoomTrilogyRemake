using System.Collections.Immutable;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryChaseRingImporter
{
    private const string CLASS = "EntityClass", RING = "brbRing", LAYER = "Layer", NAME = "Name", ID = "EntityId", SEPARATOR = "#";
    private const string HIDDEN = "HiddenInGame", PROPERTIES = "Properties", COLLECTIBLE = "b_collectible", ON = "1", OFF = "0";
    private const int EMPTY = 0;

    public static ChaseRings Read(Stream mission, IEnumerable<string> layers)
    {
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        var requested = layers.ToHashSet(StringComparer.Ordinal);
        if (requested.Count == EMPTY || requested.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("Specify the mission layers containing the chase rings.");

        var available = scene.Entities.Select(node => (string?)node.Attribute(LAYER)).OfType<string>().ToHashSet(StringComparer.Ordinal);
        if (!requested.IsSubsetOf(available))
            throw new InvalidDataException("Unknown mission layer in chase ring selection.");

        return _Rings(scene, node => node.Attribute(LAYER) is {} layer && requested.Contains(layer.Value), _Name);
    }

    public static ChaseRings Level(Stream mission) =>
        _Rings(new CryMissionScene(CryMissionDocument.Read(mission)), _ => true, node => _Name(node) + SEPARATOR + (string)node.Attribute(ID)!);

    private static ChaseRings _Rings(CryMissionScene scene, Func<XElement, bool> wanted, Func<XElement, string> name) =>
        new(scene.Entities.Where(node => (string?)node.Attribute(CLASS) == RING && wanted(node) && (string?)node.Attribute(HIDDEN) != ON
                && (string?)node.Element(PROPERTIES)?.Attribute(COLLECTIBLE) != OFF)
            .Select(node => new ChaseRing(name(node), scene.World(node).Translation)).ToImmutableArray());

    private static string _Name(XElement node) => (string?)node.Attribute(NAME) ?? throw new InvalidDataException("Unnamed chase ring.");
}
