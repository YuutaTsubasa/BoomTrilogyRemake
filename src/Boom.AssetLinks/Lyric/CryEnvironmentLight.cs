using System.Numerics;
using System.Xml.Linq;

namespace Boom.Remake.Assets.Lyric;

internal static class CryEnvironmentLight
{
    private const string ENVIRONMENT = "Environment", LIGHTING = "Lighting", SUN_VECTOR = "SunVector", TIME = "TimeOfDay", VARIABLE = "Variable";
    private const string NAME = "Name", COLOR = "Color", VALUE = "Value", MULTIPLIER = " multiplier";
    private const string SUN = "Sun color", SKY = "Sky color", GROUND = "Ambient ground color";
    private const float UNIT = 1f;

    public static LyricSceneLight? Read(XDocument mission)
    {
        var root = mission.Root;
        if (root?.Element(ENVIRONMENT)?.Element(LIGHTING)?.Attribute(SUN_VECTOR) is not {} vector || root.Element(TIME) is not {} time)
            return null;

        var direction = CryCoordinates.Vector(vector.Value);
        if (direction.LengthSquared() <= float.Epsilon)
            return null;

        var variables = time.Elements(VARIABLE).Where(v => v.Attribute(NAME) != null)
            .GroupBy(v => (string)v.Attribute(NAME)!).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        return new(Vector3.Normalize(direction), Color(SUN), Color(SKY), Color(GROUND));

        Vector3 Color(string name)
        {
            var color = variables.TryGetValue(name, out var found) && found.Attribute(COLOR) is {} text ? CryCoordinates.Vector(text.Value) : Vector3.Zero;
            var gain = variables.TryGetValue(name + MULTIPLIER, out var multiplier) && multiplier.Attribute(VALUE) is {} value
                ? CryCoordinates.Number(value.Value) : UNIT;
            return color * gain;
        }
    }
}
