using System.Globalization;
using System.Numerics;

namespace Boom.Remake.Assets.Lyric;

internal static class CryCoordinates
{
    private const char SEPARATOR = ',';

    public static Vector3 Vector(string text) => text.Split(SEPARATOR) is [var x, var y, var z]
        ? new(Number(x), Number(y), Number(z)) : throw new InvalidDataException($"Expected three coordinates: {text}");

    public static Quaternion Rotation(string text)
    {
        if (text.Split(SEPARATOR) is not [var w, var x, var y, var z])
            throw new InvalidDataException($"Expected a rotation in w,x,y,z order: {text}");

        var rotation = Quaternion.Normalize(new(Number(x), Number(y), Number(z), Number(w)));
        return float.IsFinite(rotation.W) ? rotation : throw new InvalidDataException($"Invalid rotation: {text}");
    }

    public static float Number(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && float.IsFinite(value)
            ? value : throw new InvalidDataException($"Invalid number: {text}");
}
