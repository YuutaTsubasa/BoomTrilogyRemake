using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Assets;

public readonly record struct LyricSceneLight(Vector3 SunDirection, Vector3 Sun, Vector3 Sky, Vector3 Ground)
{
    private const string SCENES = "scenes", ACTIVE_SCENE = "scene", NODES = "nodes", EXTRAS = "extras", LIGHTING = "boomLighting";
    private const string VERSION = "version", DIRECTION = "sunDirection", SUN = "sun", SKY = "sky", GROUND = "ground";
    private const int FIRST = 0, ONE_ROOT = 1, SCHEMA = 1;
    private const float NONE = 0f;

    internal static LyricSceneLight? Read(JsonElement root)
    {
        var roots = root.GetProperty(SCENES)[root.GetProperty(ACTIVE_SCENE).GetInt32()].GetProperty(NODES);
        if (roots.GetArrayLength() != ONE_ROOT)
            return null;

        var level = root.GetProperty(NODES)[roots[FIRST].GetInt32()];
        if (!level.TryGetProperty(EXTRAS, out var extras) || !extras.TryGetProperty(LIGHTING, out var light))
            return null;

        if (light.GetProperty(VERSION).GetInt32() != SCHEMA)
            throw new InvalidDataException("Unsupported Wii U scene lighting.");

        var direction = GlbData.Packed<Vector3>(light.GetProperty(DIRECTION));
        if (direction.LengthSquared() <= NONE)
            throw new InvalidDataException("The Wii U sun direction is empty.");

        return new(Vector3.Normalize(direction), GlbData.Packed<Vector3>(light.GetProperty(SUN)), GlbData.Packed<Vector3>(light.GetProperty(SKY)),
            GlbData.Packed<Vector3>(light.GetProperty(GROUND)));
    }

    public object ToJson() => new Dictionary<string, object> { [VERSION] = SCHEMA, [DIRECTION] = _Array(SunDirection), [SUN] = _Array(Sun),
        [SKY] = _Array(Sky), [GROUND] = _Array(Ground) };

    private static float[] _Array(Vector3 v) => [v.X, v.Y, v.Z];
}
