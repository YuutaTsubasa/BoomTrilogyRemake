namespace Boom.Remake.Assets;

public readonly record struct HandheldLevelEntry(string Name, string Path);
public readonly record struct HandheldLevelDirectory(HandheldLevelEntry[] Entries, string[] StagePaths)
{
    private const string LEVEL = "Level", NAME = "Name", PATH = "Path";
    private static readonly string[] NON_STAGE = ["Frontend/", "WorldMap/", "IGCStages/"];

    public static HandheldLevelDirectory Read(IEnumerable<HandheldScriptNode> roots, Func<string, bool> hasCollision)
    {
        var entries = roots.SelectMany(n => n.Descendants()).Where(n => n.Kind == HandheldNameHash.Compute(LEVEL)).Select(n =>
        {
            var name = n.Attribute(NAME)?.Text;
            var path = n.Attribute(PATH)?.Text;
            return !string.IsNullOrWhiteSpace(name) && path != null && RecipePath.IsEntry(path) ? new HandheldLevelEntry(name, path)
                : throw new InvalidDataException("Missing level name or invalid stage path in the handheld level list.");
        }).ToArray();
        var stages = entries.Select(e => e.Path).Distinct(StringComparer.Ordinal).Where(path =>
            !NON_STAGE.Any(folder => path.StartsWith(folder, StringComparison.OrdinalIgnoreCase)) && hasCollision(path)).ToArray();
        return new(entries, stages);
    }
}
