using System.Xml.Linq;

namespace Boom.Remake.Assets.Lyric;

internal static class CryIdentifiers
{
    public static Dictionary<string, XElement> Index(IEnumerable<XElement> nodes, string attribute, StringComparer comparer) =>
        nodes.Aggregate(new Dictionary<string, XElement>(comparer), (index, node) =>
        {
            var key = (string?)node.Attribute(attribute) ?? throw new InvalidDataException($"Missing {attribute} on {node.Name}.");
            if (!index.TryAdd(key, node))
                throw new InvalidDataException($"Duplicate {attribute} '{key}' on {node.Name}.");

            return index;
        });
}
