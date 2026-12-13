using System.Numerics;
using Boom.Remake.Engine;

namespace Boom.Remake.Assets.Handheld;

internal readonly record struct CrystalFloorSpringPrefab(uint Definition, Vector3 Center, float Radius)
{
    internal const string PATH = "/Scripts/Props/Common/SpringFloorA/EntityPreFab.xmb";
    private const string MODEL_NAME = "STATIC_SpringFloorA", NAME = "Name";
    private const uint BOARD = 0xb21a6a6a, MODEL = 0x26161b29, CENTER = 0x1b89d5f3, RADIUS = 0x2060ddf2;
    private const uint SPRING = 0x28b62326, TARGET = 0x93116591;
    private const int Y = sizeof(float), Z = Y + Y;
    private const float CONTACT_SKIN = .35f, ZERO = 0f, SCALE_TOLERANCE = .00001f;
    private static readonly uint IMPULSE = HandheldNameHash.Compute("Impulse");

    internal static CrystalFloorSpringPrefab Read(ReadOnlyMemory<byte> script)
    {
        var nodes = HandheldScriptReader.Read(script).SelectMany(root => root.Descendants()).ToArray();
        if (nodes.Where(n => n.Attributes.Any(a => a.Key == MODEL && a.Text == MODEL_NAME)).ToArray() is not [var model])
            throw new InvalidDataException("Expected one floor spring model.");

        var references = model.Descendants().Select(n => n.Attribute(NAME)?.Text).OfType<string>().ToHashSet(StringComparer.Ordinal);
        if (nodes.Where(n => n.Kind == BOARD && n.Attribute(NAME)?.Text is {} name && references.Contains(name)).ToArray() is not [var board])
            throw new InvalidDataException("Expected one linked floor spring shape.");

        if (board.Attributes.Where(a => a.Key == CENTER).ToArray() is not [var center] || board.Attributes.Where(a => a.Key == RADIUS).ToArray() is not [var field])
            throw new InvalidDataException("Missing or duplicate floor spring shape attribute.");

        var radius = field.ReadSingle();
        return new(HandheldNameHash.Compute(MODEL_NAME), new(center.ReadSingle(), center.ReadSingle(Y), center.ReadSingle(Z)), radius);
    }

    internal PlanarFloorSpring? Place(HandheldGeometryInstance item, ReadOnlyMemory<byte> tag)
    {
        if (HandheldStageTag.ReadUInt32(tag, SPRING, IMPULSE) is not {} bits || !string.IsNullOrEmpty(HandheldStageTag.ReadText(tag, SPRING, TARGET)))
            return null;

        var impulse = BitConverter.UInt32BitsToSingle(bits);
        if (!Matrix4x4.Decompose(item.Local, out var scale, out _, out _) || Vector3.Distance(scale, Vector3.One) > SCALE_TOLERANCE)
            throw new InvalidDataException("Unsupported scale for a Beach01 floor spring.");

        var center = Vector3.Transform(Center, item.Local);
        var direction = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, item.Local));
        if (!(float.IsFinite(impulse) && impulse > ZERO && float.IsFinite(Radius) && Radius > ZERO && direction.Y > ZERO))
            throw new InvalidDataException("Invalid Beach01 floor spring.");

        return new(new(center.X, center.Y), center.Z, Radius + CONTACT_SKIN, new(direction.X * impulse, direction.Y * impulse));
    }
}
