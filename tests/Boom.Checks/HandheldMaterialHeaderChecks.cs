using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldMaterialHeaderChecks
{
    private const int TEXTURE_SLOT = 1, ID_SLOT = 65, NAME_SLOT = 69, BLEND_SLOT = 101, FLAG_SLOT = 103, COLOR_SLOT = 105, BYTES = 109;
    private const int TRUNCATED = BYTES - sizeof(byte);
    private const uint MATERIAL = 0x10203040, TEXTURE = 0x55667788, UNTEXTURED = 0;
    private const byte NO_WRITES = 0, VOLUME = 1, VISIBLE = 2, LIT = 18, RED = 255, GREEN = 64, BLUE = 128, ALPHA = 192;
    private const ushort OPAQUE = 0, GLASS = 2, GLOW = 3, UPPER_BYTE = 256;
    private const string SAMPLE = "Sample", HELPER = "Sample_INVIS", TYPO = "Sample_Invsible", NODES = "Sample_nOdes";
    private const string PADDED_VISIBLE = "Sample\0Invisible", PADDED_NODES = "Sample_Nodes\0Other";

    [TestMethod]
    public void ReadsIdentifiersTintLightingAndBothBlendBytes()
    {
        var material = HandheldMaterialHeader.Read(_Header(SAMPLE, LIT, GLOW, TEXTURE));
        Assert.AreEqual(MATERIAL, material.Id);
        Assert.AreEqual(TEXTURE, material.DiffuseId);
        Assert.AreEqual(new Vector4(RED, GREEN, BLUE, ALPHA) / byte.MaxValue, material.Tint);
        Assert.IsTrue(material.Lit && material.AlphaBlend && material.Additive);
        Assert.IsFalse(material.Hidden || material.Opaque);
        var glass = HandheldMaterialHeader.Read(_Header(SAMPLE, VISIBLE, GLASS, TEXTURE));
        Assert.IsTrue(glass.AlphaBlend);
        Assert.IsFalse(glass.Lit || glass.Additive);
        Assert.IsTrue(HandheldMaterialHeader.Read(_Header(SAMPLE, VISIBLE, OPAQUE, TEXTURE)).Opaque);
        Assert.IsFalse(HandheldMaterialHeader.Read(_Header(SAMPLE, VISIBLE, UPPER_BYTE, TEXTURE)).Opaque);
    }

    [TestMethod]
    public void KeepsVisibleSurfacesWhenOnlyTheirNameMatchesAHelper()
    {
        static bool Hidden(string name, byte flags, uint texture = TEXTURE) =>
            HandheldMaterialHeader.Read(_Header(name, flags, OPAQUE, texture)).Hidden;
        Assert.IsTrue(Hidden(SAMPLE, NO_WRITES));
        Assert.IsTrue(Hidden(HELPER, VOLUME));
        Assert.IsTrue(Hidden(TYPO, VOLUME));
        Assert.IsFalse(Hidden(SAMPLE, VOLUME));
        Assert.IsFalse(Hidden(HELPER, VISIBLE));
        Assert.IsTrue(Hidden(NODES, VISIBLE, UNTEXTURED));
        Assert.IsFalse(Hidden(NODES, VISIBLE));
        Assert.IsFalse(Hidden(PADDED_VISIBLE, VOLUME));
        Assert.IsTrue(Hidden(PADDED_NODES, VISIBLE, UNTEXTURED));
    }

    [TestMethod]
    public void RequiresTheFullRgbaTint() =>
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldMaterialHeader.Read(new byte[TRUNCATED]));

    private static byte[] _Header(string name, byte flags, ushort blend, uint texture)
    {
        var bytes = new byte[BYTES];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(ID_SLOT), MATERIAL);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(TEXTURE_SLOT), texture);
        Encoding.ASCII.GetBytes(name).CopyTo(bytes.AsSpan(NAME_SLOT));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(BLEND_SLOT), blend);
        bytes[FLAG_SLOT] = flags;
        new byte[] { RED, GREEN, BLUE, ALPHA }.CopyTo(bytes.AsSpan(COLOR_SLOT));
        return bytes;
    }
}
