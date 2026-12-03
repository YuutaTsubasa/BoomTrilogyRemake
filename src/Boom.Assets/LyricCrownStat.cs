using System.Xml.Linq;

namespace Boom.Remake.Assets;

public static class LyricCrownStat
{
    private const string KIND = "BRBCrown", PROPERTIES = "Properties", ENABLED = "b_collectible", DISABLED = "0", STAT = "s_stat";

    public static string? Read(string kind, XElement definition)
    {
        var properties = definition.Element(PROPERTIES);
        return kind == KIND && (string?)properties?.Attribute(ENABLED) != DISABLED ? (string?)properties?.Attribute(STAT) : null;
    }
}
