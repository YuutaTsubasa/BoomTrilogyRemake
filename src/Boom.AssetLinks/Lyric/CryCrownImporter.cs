using System.Collections.Immutable;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryCrownImporter
{
    private const string CLASS = "EntityClass", CROWN = "BRBCrown", PROPERTIES = "Properties", ENABLED = "b_collectible", STAT = "s_stat", OFF = "0";

    public static ImmutableArray<LevelCrown> Read(Stream mission)
    {
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        return [.. scene.Entities.Where(node => (string?)node.Attribute(CLASS) == CROWN)
            .Select(node => (node, properties: node.Element(PROPERTIES)))
            .Where(crown => (string?)crown.properties?.Attribute(ENABLED) != OFF && !string.IsNullOrWhiteSpace((string?)crown.properties?.Attribute(STAT)))
            .Select(crown => new LevelCrown((string)crown.properties!.Attribute(STAT)!, scene.World(crown.node).Translation))
            .OrderBy(crown => crown.Stat, StringComparer.Ordinal)];
    }
}
