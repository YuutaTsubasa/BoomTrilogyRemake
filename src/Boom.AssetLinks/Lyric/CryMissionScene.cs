using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

internal sealed class CryMissionScene
{
    private const string ENTITY = "Entity", CLASS = "EntityClass", ID = "EntityId", GUID = "EntityGuid", PARENT = "ParentId";
    private const string POSITION = "Pos", ROTATION = "Rotate", SCALE = "Scale", SPAWN = "SpawnPoint", BOX = "AreaBox";
    private const string AREA = "Area", MIN = "BoxMin", MAX = "BoxMax", TARGETS = "Entities", TARGET_ID = "Id";
    private const string PROPERTIES = "Properties", X = "DimX", Y = "DimY", Z = "DimZ";
    private const float HALF = .5f;
    private readonly Dictionary<string, XElement> _entities;
    private readonly Dictionary<string, XElement> _guids;
    private readonly Dictionary<XElement, Matrix4x4> _world = [];
    private readonly HashSet<XElement> _resolving = [];

    public IEnumerable<XElement> Entities => _entities.Values;

    public CryMissionScene(XDocument mission)
    {
        var definitions = mission.Descendants(ENTITY).Where(node => node.Attribute(CLASS) != null && node.Attribute(ID) != null).ToArray();
        _entities = CryIdentifiers.Index(definitions, ID, StringComparer.Ordinal);
        _guids = CryIdentifiers.Index(definitions.Where(node => node.Attribute(GUID) != null), GUID, StringComparer.OrdinalIgnoreCase);
    }

    public XElement? Find(string? guid) => guid == null ? null : _guids.GetValueOrDefault(guid);

    public XElement? ById(string? id) => id == null ? null : _entities.GetValueOrDefault(id);

    public IEnumerable<string> SpawnTriggers()
    {
        if (Entities.Where(node => (string?)node.Attribute(CLASS) == SPAWN).ToArray() is not [var spawn])
            throw new InvalidDataException("Expected exactly one opening spawn point.");

        var position = World(spawn).Translation;
        return Entities.Where(node => (string?)node.Attribute(CLASS) == BOX && node.Element(AREA) is {} area
                && area.Attribute(MIN) is {} min && area.Attribute(MAX) is {} max
                && _Contains(node, position, CryCoordinates.Vector(min.Value), CryCoordinates.Vector(max.Value)))
            .SelectMany(node => node.Element(AREA)!.Element(TARGETS)?.Elements(ENTITY) ?? [])
            .Select(node => (string?)node.Attribute(TARGET_ID)).OfType<string>();
    }

    public IEnumerable<ChaseTrigger> Areas(string id) => Entities
        .Where(node => node.Element(AREA)?.Element(TARGETS)?.Elements(ENTITY).Any(target => (string?)target.Attribute(TARGET_ID) == id) == true)
        .Select(Box).OfType<ChaseTrigger>();

    public ChaseTrigger? Box(XElement node)
    {
        var area = node.Element(AREA);
        if ((string?)area?.Attribute(MIN) is not string min || (string?)area.Attribute(MAX) is not string max)
            return null;

        var world = World(node);
        return new(world.Translation, Vector3.TransformNormal(Vector3.UnitX, world), Vector3.TransformNormal(Vector3.UnitY, world),
            Vector3.TransformNormal(Vector3.UnitZ, world), CryCoordinates.Vector(min), CryCoordinates.Vector(max));
    }

    public ChaseTrigger? Gate(XElement entity)
    {
        var properties = entity.Element(PROPERTIES);
        if (properties?.Attribute(X) is not {} x || properties.Attribute(Y) is not {} y || properties.Attribute(Z) is not {} z)
            return null;

        var half = new Vector3(CryCoordinates.Number(x.Value), CryCoordinates.Number(y.Value), CryCoordinates.Number(z.Value)) * HALF;
        var world = World(entity);
        if (!Matrix4x4.Invert(world, out _))
            return null;

        return new(world.Translation, Vector3.TransformNormal(Vector3.UnitX, world), Vector3.TransformNormal(Vector3.UnitY, world),
            Vector3.TransformNormal(Vector3.UnitZ, world), -half, half);
    }

    private bool _Contains(XElement entity, Vector3 position, Vector3 min, Vector3 max)
    {
        if (!Matrix4x4.Invert(World(entity), out var inverse))
            return false;

        var local = Vector3.Transform(position, inverse);
        return local == Vector3.Clamp(local, min, max);
    }

    public Matrix4x4 World(XElement entity)
    {
        if (_world.TryGetValue(entity, out var cached))
            return cached;

        if (!_resolving.Add(entity))
            throw new InvalidDataException("Cyclic opening entity parent.");

        var position = entity.Attribute(POSITION) is {} p ? CryCoordinates.Vector(p.Value) : Vector3.Zero;
        var rotation = entity.Attribute(ROTATION) is {} r ? CryCoordinates.Rotation(r.Value) : Quaternion.Identity;
        var scale = entity.Attribute(SCALE) is {} s ? CryCoordinates.Vector(s.Value) : Vector3.One;
        var transform = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(position);
        if (entity.Attribute(PARENT) is {} id && _entities.TryGetValue(id.Value, out var parent))
            transform *= World(parent);

        _world.Add(entity, transform);
        _resolving.Remove(entity);
        return transform;
    }
}
