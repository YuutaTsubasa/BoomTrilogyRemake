namespace Boom.Remake.Assets;

public sealed record CrystalMapLink(string Direction, string Target, string? Path, string? Camera, string? LookAt);
public sealed record CrystalMapNode(string Id, string Island, string Camera, string Spawn, string? Waypoint, string? RouteMesh,
    string Title, string Info, string? House, string? DestinationIsland, CrystalMapLink[] Links);
public sealed record CrystalMapIsland(string Id, string Archive, string Entrance, CrystalMapNode[] Nodes);
public sealed record CrystalMapNavigation(CrystalMapIsland[] Islands)
{
    private const string ID = "Id", FILE = "File", HOUSE_TYPE = "HouseType", ISLAND = "Island", NODE = "Node";
    private const string UP = "up", DOWN = "down", LEFT = "left", RIGHT = "right", ISLANDS = "Levels/Islands/", ARCHIVE = "/All_Combined.asan.cooked";
    private const char SLASH = '/';
    private const uint CAMERA = 2444608160, SPAWN = 3001391775, WAYPOINT = 638873847, ROUTE = 3177738031, TITLE = 2573315508, INFO = 2663409651;
    private const uint HOP = 2446324957, ENTRANCE = 1370141253, DIRECTION = 1824003935, TARGET = 2480208637;
    private const uint WALK = 2977324530, PAN = 2191555968, LOOK_AT = 3381595597;

    public static CrystalMapNavigation Read(IEnumerable<HandheldScriptNode> script, Func<string?, string, string> localize)
    {
        var islands = script.SelectMany(root => root.Descendants()).Where(i => i.Kind == HandheldNameHash.Compute(ISLAND)).Select(i =>
        {
            var id = _Required(i, ID);
            var file = _Required(i, FILE);
            if (!file.StartsWith(ISLANDS, StringComparison.Ordinal) || !file.EndsWith(ARCHIVE, StringComparison.Ordinal) || !RecipePath.IsEntry(file))
                throw new InvalidDataException($"Invalid island scene path for {id}.");

            var nodes = i.Children.Where(n => n.Kind == HandheldNameHash.Compute(NODE)).Select(n =>
            {
                var name = _Required(n, ID);
                var links = n.Children.Where(c => _Text(c, DIRECTION) != null).Select(_Link).ToArray();
                return new CrystalMapNode(name, id, _Required(n, CAMERA), _Required(n, SPAWN), _Text(n, WAYPOINT), _Text(n, ROUTE),
                    localize(_Text(n, TITLE), name), localize(_Text(n, INFO), string.Empty), n.Children.Select(c => c.Attribute(HOUSE_TYPE)?.Text).OfType<string>().FirstOrDefault(),
                    n.Children.Select(c => _Text(c, HOP)).OfType<string>().FirstOrDefault(), links);
            }).ToArray();
            return new CrystalMapIsland(id, SLASH + file, _Required(i, ENTRANCE), nodes);
        }).ToArray();
        var islandIds = islands.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        var nodeIds = islands.SelectMany(i => i.Nodes).Select(n => n.Id).ToHashSet(StringComparer.Ordinal);
        if (!islands.Any() || islandIds.Count != islands.Length || nodeIds.Count != islands.Sum(i => i.Nodes.Length) ||
            islands.Any(i => !i.Nodes.Any(n => n.Id == i.Entrance) ||
                i.Nodes.Any(n => n.DestinationIsland != null && !islandIds.Contains(n.DestinationIsland) || n.Links.Any(l => !nodeIds.Contains(l.Target)))))
            throw new InvalidDataException("Duplicate or unresolved island navigation reference.");

        return new(islands);
    }

    private static CrystalMapLink _Link(HandheldScriptNode node)
    {
        var direction = _Required(node, DIRECTION);
        if (direction is not (UP or DOWN or LEFT or RIGHT))
            throw new InvalidDataException($"Unknown island direction {direction}.");

        return new(direction, _Required(node, TARGET), _Text(node, WALK), _Text(node, PAN), _Text(node, LOOK_AT));
    }

    private static string _Required(HandheldScriptNode node, string field) => node.Attribute(field)?.Text
        ?? throw new InvalidDataException($"Missing island field {field}.");
    private static string _Required(HandheldScriptNode node, uint key) => _Text(node, key)
        ?? throw new InvalidDataException($"Missing island field {key}.");
    private static string? _Text(HandheldScriptNode node, uint key) => node.Attributes.FirstOrDefault(a => a.Key == key)?.Text;
}
