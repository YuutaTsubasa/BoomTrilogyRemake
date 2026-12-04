using System.Buffers.Binary;
using System.Numerics;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldLightHeaderChecks
{
    private const int TYPE = 1, RED = 7, GREEN = 8, BLUE = 9, POWER = 11, ID = 27, BYTES = 31;
    private const int TRUNCATED = BYTES - sizeof(byte);
    private const uint LIGHT_ID = 0x1234fedc;
    private const byte AMBIENT = 0, DIRECTIONAL = 1, OTHER = 2, HALF = 127, DIM = 31;
    private const float DOUBLE_BRIGHTNESS = 2f;

    [TestMethod]
    public void PreservesTheHdrPowerAndNormalizesTheWorldAxis()
    {
        var light = HandheldLightHeader.Read(_Header(DIRECTIONAL));
        Assert.AreEqual(LIGHT_ID, light.Id);
        Assert.AreEqual(DIRECTIONAL, light.Type);
        Assert.AreEqual(new Vector3(byte.MaxValue, HALF, DIM) * (DOUBLE_BRIGHTNESS / byte.MaxValue), light.Color);
        Assert.AreEqual(Vector3.UnitZ, light.Direction(Vector3.UnitZ * DOUBLE_BRIGHTNESS));
    }

    [TestMethod]
    public void AmbientHasNoDirectionAndUnsupportedLightsAreOmitted()
    {
        Assert.AreEqual(Vector3.Zero, HandheldLightHeader.Read(_Header(AMBIENT)).Direction(Vector3.UnitX));
        Assert.IsNull(HandheldLightHeader.Read(_Header(OTHER)).Direction(Vector3.UnitX));
        var sun = HandheldLightHeader.Read(_Header(DIRECTIONAL));
        Assert.IsNull(sun.Direction(Vector3.Zero));
        Assert.IsNull(sun.Direction(new(float.NaN)));
    }

    [TestMethod]
    public void RejectsAnIncompleteIdentifier() =>
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldLightHeader.Read(new byte[TRUNCATED]));

    private static byte[] _Header(byte type)
    {
        var bytes = new byte[BYTES];
        bytes[TYPE] = type;
        bytes[RED] = byte.MaxValue;
        bytes[GREEN] = HALF;
        bytes[BLUE] = DIM;
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(POWER), DOUBLE_BRIGHTNESS);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(ID), LIGHT_ID);
        return bytes;
    }
}
