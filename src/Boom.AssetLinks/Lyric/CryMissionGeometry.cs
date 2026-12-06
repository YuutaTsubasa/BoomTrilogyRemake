using System.Xml.Linq;

namespace Boom.Remake.Assets.Lyric;

internal static class CryMissionGeometry
{
    private const string NAME = "Name", CLASS = "EntityClass", GEOMETRY = "Geometry", PROPERTIES = "Properties", MODEL = "object_Model";
    private const string GEOM_ENTITY = "GeomEntity", DESTRUCTABLE = "brbDestructable", ANIMATED = "AnimObject", UBER = "UberEntity", BOOST = "brbAcceleratorPad";
    private const string CGF = ".cgf";
    private static readonly HashSet<string> STATIC = new([GEOM_ENTITY, DESTRUCTABLE, ANIMATED, UBER, BOOST], StringComparer.Ordinal);

    public static IEnumerable<Brush> Read(XDocument mission)
    {
        var scene = new CryMissionScene(mission);
        return scene.Entities.Where(entity => STATIC.Contains((string?)entity.Attribute(CLASS) ?? string.Empty))
            .Select(entity => (Entity: entity, Path: (string?)entity.Attribute(GEOMETRY) ?? (string?)entity.Element(PROPERTIES)?.Attribute(MODEL)))
            .Where(item => item.Path is string path && path.EndsWith(CGF, StringComparison.OrdinalIgnoreCase) && RecipePath.IsEntry(path))
            .Select(item =>
            {
                var world = scene.World(item.Entity);
                return new Brush(item.Path!, world.Translation, world.Translation, world) { Entity = (string?)item.Entity.Attribute(NAME) };
            });
    }
}
