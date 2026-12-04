using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryRoadImporter
{
    private const float DEFAULT_WIDTH = 2, HALVES = 2, LEVEL_BANK = 0;
    private const int AMBIGUOUS = 2;
    private const string OBJECT = "Object", TYPE = "Type", ROAD = "Road", NAME = "Name", WIDTH = "Width";
    private const string POINTS = "Points", POINT = "Point", POSITION = "Pos", BACK = "Back", FORWARD = "Forw", ANGLE = "Angle";
    private const char SEPARATOR = ',';

    public static RoadDefinition Read(Stream mission, string name)
    {
        var matches = XDocument.Load(mission).Descendants(OBJECT)
            .Where(node => (string?)node.Attribute(TYPE) == ROAD && (string?)node.Attribute(NAME) == name)
            .Take(AMBIGUOUS).ToArray();
        if (matches is not [var road])
            throw new InvalidDataException($"Expected one road named {name}.");

        var nodes = road.Element(ROAD)?.Element(POINTS)?.Elements(POINT)
            ?? throw new InvalidDataException($"Missing control points in {name}.");
        var width = road.Attribute(WIDTH) is {} size ? _Number(size.Value) : DEFAULT_WIDTH;
        return new(name, width / HALVES, nodes.Select(_Point).ToImmutableArray());
    }

    private static RoadControlPoint _Point(XElement node)
    {
        var position = _Vector((string?)node.Attribute(POSITION) ?? throw new InvalidDataException("Missing road position."));
        return new(position, _Handle(node, BACK, position), _Handle(node, FORWARD, position),
            node.Attribute(ANGLE) is {} bank ? _Number(bank.Value) : LEVEL_BANK);
    }

    private static Vector3 _Handle(XElement node, string key, Vector3 fallback) =>
        (string?)node.Attribute(key) is string value ? _Vector(value) : fallback;

    private static Vector3 _Vector(string text) => text.Split(SEPARATOR) is [var x, var y, var z]
        ? new(_Number(x), _Number(y), _Number(z))
        : throw new InvalidDataException($"Expected three road coordinates: {text}");

    private static float _Number(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && float.IsFinite(value)
            ? value : throw new InvalidDataException($"Invalid road number: {text}");
}
