using System.Collections.Immutable;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryChaseRingImporter
{
    private const string CLASS = "EntityClass", RING = "brbRing", LAYER = "Layer", NAME = "Name";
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

        var rings = scene.Entities.Where(node => (string?)node.Attribute(CLASS) == RING && node.Attribute(LAYER) is {} layer
            && requested.Contains(layer.Value) && (string?)node.Attribute(HIDDEN) != ON
            && (string?)node.Element(PROPERTIES)?.Attribute(COLLECTIBLE) != OFF);
        return new(rings.Select(node => new ChaseRing((string?)node.Attribute(NAME) ?? throw new InvalidDataException("Unnamed chase ring."),
            scene.World(node).Translation)).ToImmutableArray());
    }
}
