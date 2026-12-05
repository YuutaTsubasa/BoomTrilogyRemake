using System.Collections.Immutable;
using System.Globalization;
using System.Xml.Linq;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class CryBoostPadImporter
{
    private const string CLASS = "EntityClass", PAD = "brbAcceleratorPad", LAYER = "Layer", NAME = "Name", HIDDEN = "HiddenInGame", ON = "1";
    private const string PROPERTIES = "Properties", ACTIVE = "bActive", SPEED = "boostSpeed", SECONDS = "boostTime", ACCELERATION = "acceleration";

    public static ImmutableArray<ChaseBoostPad> Read(Stream mission, string layer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(layer);
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        return scene.Entities.Where(node => (string?)node.Attribute(CLASS) == PAD && (string?)node.Attribute(LAYER) == layer
                && (string?)node.Attribute(HIDDEN) != ON && (string?)node.Element(PROPERTIES)?.Attribute(ACTIVE) == ON)
            .Select(node => _Pad(scene, node)).ToImmutableArray();
    }

    private static ChaseBoostPad _Pad(CryMissionScene scene, XElement node)
    {
        var properties = node.Element(PROPERTIES)!;
        var pad = new ChaseBoostPad((string?)node.Attribute(NAME) ?? string.Empty, scene.World(node).Translation,
            _Number(properties, SPEED), _Number(properties, SECONDS), _Number(properties, ACCELERATION));
        return pad.Valid ? pad : throw new InvalidDataException($"Invalid boost pad {pad.Name}.");
    }

    private static float _Number(XElement properties, string key) => properties.Attribute(key) is {} value
        && float.TryParse(value.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
        ? number : throw new InvalidDataException($"Boost pad is missing {key}.");
}
