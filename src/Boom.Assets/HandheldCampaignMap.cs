namespace Boom.Remake.Assets;

public sealed record HandheldMapStage(string Node, string Path, string Title, string Island, string Mode, int Badges, bool HasCollision,
    int? TargetSeconds = null, int? TargetRings = null)
{
    private const string HOVERCRAFT = "hovercraft";
    public bool Playable => HasCollision || Mode == HOVERCRAFT;
}
public sealed record HandheldWaypoint(string Id, string[] Neighbors, HandheldMapStage? Stage = null);
public sealed record HandheldCampaignMap(string Start, bool HasBadges, HandheldWaypoint[] Nodes)
{
    private const string ISLAND = "Island", NODE = "Node", LEVEL = "Level", ID = "Id", TYPE = "Type";
    private const uint ENTRY = 1370141253, HOP_ISLAND = 2446324957, PLANE_ISLAND = 1841544888, DESTINATION = 2480208637;
    private const uint HEADER = 2573315508, ISLAND_NAME = 2932523391, BADGES = 2560568139, SECONDS = 3747484206, RINGS = 1504644722;
    private const int ZERO = 0;

    public static HandheldCampaignMap Read(IEnumerable<HandheldScriptNode> map, HandheldLevelDirectory levels,
        Func<string?, string, string> localize, IEnumerable<HandheldScriptNode>? crystalRecords)
    {
        var islands = map.SelectMany(root => root.Descendants()).Where(n => n.Kind == HandheldNameHash.Compute(ISLAND)).ToArray();
        if (islands.Length == ZERO)
            throw new InvalidDataException("No islands in handheld campaign map.");

        var entries = islands.ToDictionary(n => _Required(n, ID), n => _Text(n, ENTRY) ?? throw new InvalidDataException("Missing island entrance."));
        var catalog = levels.Entries.ToDictionary(e => e.Name, e => e.Path, StringComparer.OrdinalIgnoreCase);
        var playable = levels.StagePaths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var targets = (crystalRecords ?? []).SelectMany(n => n.Children).Where(n => n.Kind == HandheldNameHash.Compute(LEVEL) && _Field(n, SECONDS) != null)
            .ToDictionary(n => _Required(n, ID), n => (Seconds: _Seconds(n), Rings: _Field(n, RINGS)?.ReadInt32()), StringComparer.Ordinal);
        var nodes = islands.SelectMany(island => island.Children.Where(n => n.Kind == HandheldNameHash.Compute(NODE)).Select(n =>
        {
            var id = _Required(n, ID);
            var neighbors = n.Children.Select(c => _Text(c, DESTINATION) ??
                entries.GetValueOrDefault(_Text(c, HOP_ISLAND) ?? _Text(c, PLANE_ISLAND) ?? string.Empty)).OfType<string>().Distinct(StringComparer.Ordinal).ToArray();
            var level = n.Children.FirstOrDefault(c => c.Kind == HandheldNameHash.Compute(LEVEL));
            if (level?.Attribute(LEVEL)?.Text is not {} name)
                return new HandheldWaypoint(id, neighbors);

            if (!catalog.TryGetValue(name, out var path))
                throw new InvalidDataException($"Missing handheld map stage {name}.");

            var hasTarget = targets.TryGetValue(name, out var target);
            return new HandheldWaypoint(id, neighbors, new(id, path, localize(_Text(n, HEADER), id), localize(_Text(island, ISLAND_NAME), _Required(island, ID)),
                _Required(level, TYPE), _Field(n, BADGES)?.ReadInt32() ?? ZERO, playable.Contains(path), hasTarget ? target.Seconds : null, target.Rings));
        })).ToArray();
        var ids = nodes.Select(n => n.Id).ToHashSet(StringComparer.Ordinal);
        if (ids.Count != nodes.Length || !ids.IsSupersetOf(entries.Values) || !ids.IsSupersetOf(nodes.SelectMany(n => n.Neighbors)))
            throw new InvalidDataException("Duplicate or unresolved waypoint in handheld campaign map.");

        return new(entries[_Required(islands[ZERO], ID)], crystalRecords != null, nodes);
    }

    private static int _Seconds(HandheldScriptNode row)
    {
        var value = _Field(row, SECONDS)!.ReadSingle();
        return float.IsFinite(value) && value >= ZERO && value < int.MaxValue ? (int)value : throw new InvalidDataException("Invalid target time in handheld campaign.");
    }

    private static string _Required(HandheldScriptNode node, string key) => node.Attribute(key)?.Text
        ?? throw new InvalidDataException($"Missing handheld map field {key}.");
    private static HandheldScriptAttribute? _Field(HandheldScriptNode node, uint key) => node.Attributes.FirstOrDefault(a => a.Key == key);
    private static string? _Text(HandheldScriptNode node, uint key) => _Field(node, key)?.Text;
}
