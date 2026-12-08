using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldMaterialHeaderChecks
{
    private const int TEXTURE_SLOT = 1, ID_SLOT = 65, NAME_SLOT = 69, BLEND_SLOT = 101, CULL_SLOT = 102, FLAG_SLOT = 103, COLOR_SLOT = 105, BYTES = 109;
    private const int TRUNCATED = BYTES - sizeof(byte);
    private const uint MATERIAL = 0x10203040, TEXTURE = 0x55667788, UNTEXTURED = 0;
    private const byte NO_WRITES = 0, VOLUME = 1, VISIBLE = 2, LIT = 18, RED = 255, GREEN = 64, BLUE = 128, ALPHA = 192;
    private const byte OPAQUE = 0, GLASS = 2, GLOW = 3, DEFAULT_CULL = 0, ALTERNATE_CULL = 2;
    private const string SAMPLE = "Sample", HELPER = "Sample_INVIS", TYPO = "Sample_Invsible", NODES = "Sample_nOdes";
    private const string OVERRIDE = "PreviewVolume", PADDED_OVERRIDE = "previewvolume\0Other";
    private const string PADDED_VISIBLE = "Sample\0Invisible", PADDED_NODES = "Sample_Nodes\0Other";

    [TestMethod]
    public void ReadsIdentifiersTintLightingAndIndependentBlendAndCullModes()
    {
        var material = HandheldMaterialHeader.Read(_Header(SAMPLE, LIT, GLOW, TEXTURE, ALTERNATE_CULL));
        Assert.AreEqual(MATERIAL, material.Id);
        Assert.AreEqual(TEXTURE, material.DiffuseId);
        Assert.AreEqual(new Vector4(RED, GREEN, BLUE, ALPHA) / byte.MaxValue, material.Tint);
        Assert.IsTrue(material.Lit && material.AlphaBlend && material.Additive);
        Assert.AreEqual(GLOW, material.BlendMode);
        Assert.AreEqual(ALTERNATE_CULL, material.CullMode);
        Assert.IsFalse(material.Hidden || material.UsesOpaquePass);
        var glass = HandheldMaterialHeader.Read(_Header(SAMPLE, VISIBLE, GLASS, TEXTURE));
        Assert.IsTrue(glass.AlphaBlend);
        Assert.IsFalse(glass.Lit || glass.Additive);
        Assert.IsTrue(HandheldMaterialHeader.Read(_Header(SAMPLE, VISIBLE, OPAQUE, TEXTURE)).UsesOpaquePass);
        var culled = HandheldMaterialHeader.Read(_Header(SAMPLE, VISIBLE, OPAQUE, TEXTURE, ALTERNATE_CULL));
        Assert.IsFalse(culled.UsesOpaquePass || culled.Additive || culled.AlphaBlend);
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
    public void HidesOnlyConfiguredTranslucentVolumes()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { OVERRIDE };
        Assert.IsFalse(HandheldMaterialHeader.Read(_Header(OVERRIDE, VOLUME, GLASS, TEXTURE)).Hidden);
        Assert.IsTrue(HandheldMaterialHeader.Read(_Header(OVERRIDE, VOLUME, GLASS, TEXTURE), names).Hidden);
        Assert.IsTrue(HandheldMaterialHeader.Read(_Header(PADDED_OVERRIDE, VOLUME, GLASS, TEXTURE), names).Hidden);
        Assert.IsFalse(HandheldMaterialHeader.Read(_Header(OVERRIDE, VOLUME, OPAQUE, TEXTURE), names).Hidden);
        Assert.IsFalse(HandheldMaterialHeader.Read(_Header(OVERRIDE, VISIBLE, GLASS, TEXTURE), names).Hidden);
        Assert.IsFalse(HandheldMaterialHeader.Read(_Header(SAMPLE, VOLUME, GLASS, TEXTURE), names).Hidden);
    }

    [TestMethod]
    public void RequiresTheFullRgbaTint() =>
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldMaterialHeader.Read(new byte[TRUNCATED]));

    private static byte[] _Header(string name, byte flags, byte blend, uint texture, byte cull = DEFAULT_CULL)
    {
        var bytes = new byte[BYTES];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(ID_SLOT), MATERIAL);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(TEXTURE_SLOT), texture);
        Encoding.ASCII.GetBytes(name).CopyTo(bytes.AsSpan(NAME_SLOT));
        bytes[BLEND_SLOT] = blend;
        bytes[CULL_SLOT] = cull;
        bytes[FLAG_SLOT] = flags;
        new byte[] { RED, GREEN, BLUE, ALPHA }.CopyTo(bytes.AsSpan(COLOR_SLOT));
        return bytes;
    }
}
