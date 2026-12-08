using System.Buffers.Binary;
using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Handheld;
using Boom.Remake.Images;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class HandheldSceneLayoutChecks
{
    private const uint DIFFUSE = 81, UNUSED = 82;
    private const int TEXTURE_ID = 1, MATERIAL_DIFFUSE = 1, MATERIAL_ID = 65, MATERIAL_FLAGS = 103, MATERIAL_COLOR = 105, PIXEL_BYTES = 4;
    private const byte COLOR_WRITE = 2;
    private const string MATERIAL = "MATL", MATERIAL_HEADER = "MTLH", TEXTURE = "TEXR", TEXTURE_HEADER = "TXRH", IMAGE = "T3DS";
    private const string SCENE = "fixture", MISSING_DIFFUSE = "TEXR with ID 81";
    private static readonly byte[] PIXEL_RGBA = [15, 255, 110, 20];
    private const string LIGHT = "LITB", LIGHT_HEADER = "LITH", LIGHT_INSTANCE = "LINS", LIGHT_INSTANCE_HEADER = "LINH";
    private const uint INHERITED_MASK = 0x40, DIRECT_MASK = 0x3, LIGHT_ID = 99;
    private const int LIGHT_TYPE = 1, LIGHT_RED = 7, LIGHT_POWER = 11, LIGHT_ID_OFFSET = 27;
    private const byte DIRECTIONAL = 1, AMBIENT = 0, UNSUPPORTED = 2;
    private const float ZERO_SCALE = 0f, NEGATIVE_SCALE = -1f;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CooksPlacedMeshesAndReferencedDiffuseFromArchives(bool wrapped)
    {
        var assets = _SceneAssets(wrapped, _Diffuse(DIFFUSE, CardTextureChecks.TextureFixture()), _Diffuse(UNUSED, []));
        using var output = new MemoryStream();
        var skipped = AsanSceneCook.Write(output, SCENE, assets, _SceneWorld(wrapped));
        var scene = StaticGlbScene.Read(SCENE, output.ToArray());

        Assert.AreEqual(SECOND, skipped);
        Assert.HasCount(SECOND + SECOND, scene.Placements);
        Assert.HasCount(SECOND, scene.Meshes);
        CollectionAssert.AreEqual(new[] { START, START }, scene.Placements.Select(placement => placement.Mesh).ToArray());
        Assert.AreEqual(Matrix4x4.CreateTranslation(Vector3.UnitX * TRANSLATION), scene.Placements[START].Transform);
        var material = scene.Materials.Single();
        Assert.IsNotNull(material.DiffusePng);
        CollectionAssert.AreEqual(PIXEL_RGBA, PngImage.Decode(material.DiffusePng.Value.Span).Rgba[..PIXEL_BYTES]);
        Assert.IsEmpty(scene.Lights);
    }

    [TestMethod]
    [DataRow(ZERO_SCALE)]
    [DataRow(NEGATIVE_SCALE)]
    public void CooksEffectivePlacementMasksAndUnscaledLightDirections(float forwardScale)
    {
        var assets = _SceneAssets(false, _Diffuse(DIFFUSE, CardTextureChecks.TextureFixture()));
        byte[] profile = [.. _Instance(KNOWN, KNOWN, DISABLED, INHERITED_MASK),
            .. _Instance(MISSING, MISSING, DISABLED, INHERITED_MASK),
            .. _Instance(MISSING, MISSING, DISABLED, DIRECT_MASK),
            .. _Instance(FIRST_INSTANCE, KNOWN, ENABLED, lightMask: START),
            .. _Instance(SECOND_INSTANCE, KNOWN, ENABLED, DIRECT_MASK),
            .. _Lighting(DIRECTIONAL, LIGHT_ID, DIRECT_MASK, forwardScale),
            .. _Lighting(AMBIENT, LIGHT_ID + SECOND, INHERITED_MASK),
            .. _Lighting(UNSUPPORTED, LIGHT_ID - SECOND, DIRECT_MASK)];
        using var output = new MemoryStream();
        AsanSceneCook.Write(output, SCENE, assets, _Chunk(FORM, _Chunk(PROFILE, profile)));
        var scene = StaticGlbScene.Read(SCENE, output.ToArray());

        CollectionAssert.AreEqual(new[] { INHERITED_MASK, DIRECT_MASK }, scene.Placements.Select(node => node.LightMask).ToArray());
        CollectionAssert.AreEqual(new[] { new StaticSceneLight(DIRECT_MASK, Vector3.UnitX, Vector3.UnitZ),
            new StaticSceneLight(INHERITED_MASK, Vector3.UnitX, Vector3.Zero) }, scene.Lights);
    }

    [TestMethod]
    public void RejectsMissingOrAmbiguousReferencedTexturesBeforeWriting()
    {
        using var output = new MemoryStream();
        var world = _SceneWorld(wrapped: false);
        var missing = _SceneAssets(false);
        var block = _Diffuse(DIFFUSE, CardTextureChecks.TextureFixture());
        var duplicate = _SceneAssets(false, block, block);
        Assert.Contains(MISSING_DIFFUSE, Assert.ThrowsExactly<InvalidDataException>(() => AsanSceneCook.Write(output, SCENE, missing, world)).Message);
        Assert.Contains(MISSING_DIFFUSE, Assert.ThrowsExactly<InvalidDataException>(() => AsanSceneCook.Write(output, SCENE, duplicate, world)).Message);
        Assert.AreEqual((long)START, output.Length);
    }

    private static byte[] _SceneAssets(bool wrapped, params byte[][] textures)
    {
        var mesh = HandheldMeshChecks.Fixture();
        var header = new byte[HandheldMaterialHeader.BYTES];
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(MATERIAL_ID), HandheldMeshChecks.MATERIAL);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(MATERIAL_DIFFUSE), DIFFUSE);
        header[MATERIAL_FLAGS] = COLOR_WRITE;
        header.AsSpan(MATERIAL_COLOR, PIXEL_BYTES).Fill(byte.MaxValue);
        var unused = new byte[HandheldMaterialHeader.ID_BYTES];
        BinaryPrimitives.WriteUInt32LittleEndian(unused.AsSpan(MATERIAL_ID), UNUSED);
        byte[] assets = [.. _Definition(KNOWN, HandheldMeshChecks.MESH_ID), .. _Chunk(mesh.Tag, mesh.Payload.ToArray()),
            .. _Chunk(MATERIAL, _Chunk(MATERIAL_HEADER, header)), .. _Chunk(MATERIAL, _Chunk(MATERIAL_HEADER, unused)), .. textures.SelectMany(bytes => bytes)];
        return wrapped ? _Chunk(ASSET_ARCHIVE, _Chunk(DATABASE, assets)) : _Chunk(FORM, _Chunk(PROFILE, assets));
    }

    private static byte[] _SceneWorld(bool wrapped)
    {
        byte[] instances = [.. _Instance(FIRST_INSTANCE, KNOWN, ENABLED), .. _Instance(SECOND_INSTANCE, KNOWN, ENABLED),
            .. _Instance(TEMPLATE, MISSING, ENABLED)];
        var form = _Chunk(FORM, _Chunk(PROFILE, instances));
        return wrapped ? _Chunk(WORLD_ARCHIVE, form) : form;
    }

    private static byte[] _Diffuse(uint id, byte[] ctpk)
    {
        var header = new byte[TEXTURE_ID + WORD];
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(TEXTURE_ID), id);
        return _Chunk(TEXTURE, [.. _Chunk(TEXTURE_HEADER, header), .. _Chunk(IMAGE, ctpk)]);
    }

    private static byte[] _Lighting(byte type, uint id, uint mask, float forwardScale = UNIT)
    {
        var header = new byte[LIGHT_ID_OFFSET + WORD];
        header[LIGHT_TYPE] = type;
        header[LIGHT_RED] = byte.MaxValue;
        BinaryPrimitives.WriteSingleLittleEndian(header.AsSpan(LIGHT_POWER), UNIT);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(LIGHT_ID_OFFSET), id);
        return [.. _Chunk(LIGHT, _Chunk(LIGHT_HEADER, header)),
            .. _Chunk(LIGHT_INSTANCE, _Chunk(LIGHT_INSTANCE_HEADER, _InstanceHeader(FIRST_INSTANCE, id, ENABLED, mask, forwardScale)))];
    }
}
