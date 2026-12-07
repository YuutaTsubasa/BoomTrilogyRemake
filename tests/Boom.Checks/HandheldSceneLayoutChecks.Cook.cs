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
}
