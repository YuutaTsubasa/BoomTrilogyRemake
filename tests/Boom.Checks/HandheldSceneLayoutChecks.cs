using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed partial class HandheldSceneLayoutChecks
{
    private const string FORM = "FORM", PROFILE = "PROF", GEOMETRY = "GEOB", GEO_HEADER = "GEOH", LOD = "GLOD";
    private const string INSTANCE = "GINS", INSTANCE_HEADER = "GINH", ASSET_ARCHIVE = "ASAN", DATABASE = "ASDB", WORLD_ARCHIVE = "ASWW";
    private const string MESH = "MESH", MESH_HEADER = "MSHH", SUBMESH = "SMSH";
    private const int WORD = sizeof(uint), START = 0, SECOND = 1, FAILURE = 1, GEO_ID = 25, LOD_MESH = 1;
    private const int INSTANCE_SIZE = 94, RIGHT = 2, FORWARD_Z = 22, POSITION = 26, SCALE = 38, PLACED = 50, ID = 54, DEFINITION = 58;
    private const int LIGHT_MASK_OFFSET = 110;
    private const int MESH_ID_OFFSET = 17;
    private const byte ENABLED = 1, DISABLED = 0;
    private const uint KNOWN = 7, MISSING = 9, ZERO_MESH = 0, OTHER_MESH = 2, FIRST_INSTANCE = 21, SECOND_INSTANCE = 22, TEMPLATE = 23;
    private const float UNIT = 1f, TRANSLATION = 3f;
    private const string APP = "Boom.AssetLinks.dll", COMMAND = "inspect-handheld-scene", ASSET_FILE = "assets.bin", WORLD_FILE = "world.bin";
    private const string SUMMARY = "Placed: 2, resolved mesh IDs: 1, unresolved: 1, decoded meshes: 1.";
    private const string BAD_ASSETS = "Invalid assets archive", BAD_WORLD = "Invalid world archive";
    private const string ABSENT_FILE = "missing.bin";

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ResolvesPlacedGeometryAndRetainsMissingReferences(bool wrapped)
    {
        var definitions = _Definition(KNOWN, ZERO_MESH);
        byte[] instances = [.. _Instance(FIRST_INSTANCE, KNOWN, ENABLED), .. _Instance(TEMPLATE, KNOWN, DISABLED),
            .. _Instance(SECOND_INSTANCE, MISSING, ENABLED)];
        var form = _Chunk(FORM, _Chunk(PROFILE, instances));
        var assets = wrapped ? _Chunk(ASSET_ARCHIVE, _Chunk(DATABASE, definitions)) : _Chunk(FORM, _Chunk(PROFILE, definitions));
        var world = wrapped ? _Chunk(WORLD_ARCHIVE, form) : form;
        var placed = HandheldSceneLayout.Read(assets, world);

        CollectionAssert.AreEqual(new[] { FIRST_INSTANCE, SECOND_INSTANCE }, placed.Select(item => item.Instance.Id).ToArray());
        Assert.AreEqual(Matrix4x4.CreateTranslation(Vector3.UnitX * TRANSLATION), placed[START].Instance.Local);
        Assert.AreEqual<uint?>(ZERO_MESH, placed[START].MeshId);
        Assert.IsNull(placed[SECOND].MeshId);
    }

    [TestMethod]
    public void RejectsAmbiguousGeometryAndMissingInstanceHeaders()
    {
        byte[] definitions = [.. _Definition(KNOWN, ZERO_MESH), .. _Definition(KNOWN, OTHER_MESH)];
        var assets = _Chunk(FORM, _Chunk(PROFILE, definitions));
        var world = _Chunk(FORM, _Chunk(PROFILE, _Instance(FIRST_INSTANCE, KNOWN, ENABLED)));
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldSceneLayout.Read(assets, world));
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldSceneLayout.Read(assets, _Chunk(FORM, _Chunk(PROFILE, _Chunk(INSTANCE, [])))));
    }

    [TestMethod]
    public void DecodesOnlyReferencedMeshesAndRejectsMissingOrDuplicatePayloads()
    {
        HandheldPlacedGeometry[] placed = [new(default, ZERO_MESH), new(default, ZERO_MESH), new(default, null)];
        var mesh = _Mesh(ZERO_MESH);
        var assets = _Chunk(FORM, _Chunk(PROFILE, [.. mesh, .. _Mesh(OTHER_MESH, broken: true)]));
        var decoded = HandheldSceneLayout.ReadMeshes(assets, placed);
        CollectionAssert.AreEqual(new[] { ZERO_MESH }, decoded.Keys.ToArray());
        Assert.AreEqual(ZERO_MESH, decoded[ZERO_MESH].Id);
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldSceneLayout.ReadMeshes(assets, [new(default, OTHER_MESH)]));
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldSceneLayout.ReadMeshes(assets, [new(default, MISSING)]));
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldSceneLayout.ReadMeshes(_Chunk(FORM, _Chunk(PROFILE, [.. mesh, .. mesh])), placed));
        Assert.IsEmpty(HandheldSceneLayout.ReadMeshes(_Chunk(FORM, _Chunk(PROFILE, _Chunk(MESH, []))), [new(default, null)]));
    }

    [TestMethod]
    public void ReportsResolvedAndUnresolvedReferencesThroughTheCommand()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var assets = Path.Combine(directory.FullName, ASSET_FILE);
            var world = Path.Combine(directory.FullName, WORLD_FILE);
            File.WriteAllBytes(assets, _Chunk(FORM, _Chunk(PROFILE, [.. _Definition(KNOWN, ZERO_MESH), .. _Mesh(ZERO_MESH)])));
            byte[] instances = [.. _Instance(FIRST_INSTANCE, KNOWN, ENABLED), .. _Instance(SECOND_INSTANCE, MISSING, ENABLED)];
            File.WriteAllBytes(world, _Chunk(FORM, _Chunk(PROFILE, instances)));
            var result = CheckProcess.Dotnet(directory.FullName, Path.Combine(AppContext.BaseDirectory, APP), COMMAND, assets, world);
            result.ExpectExit(START);
            Assert.Contains(SUMMARY, result.Output);
            File.WriteAllBytes(world, []);
            var badWorld = CheckProcess.Dotnet(directory.FullName, Path.Combine(AppContext.BaseDirectory, APP), COMMAND, assets, world);
            badWorld.ExpectExit(FAILURE);
            Assert.Contains(BAD_WORLD, badWorld.Error);
            File.WriteAllBytes(assets, []);
            var badAssets = CheckProcess.Dotnet(directory.FullName, Path.Combine(AppContext.BaseDirectory, APP), COMMAND, assets, world);
            badAssets.ExpectExit(FAILURE);
            Assert.Contains(BAD_ASSETS, badAssets.Error);
            var absent = Path.Combine(directory.FullName, ABSENT_FILE);
            var missing = CheckProcess.Dotnet(directory.FullName, Path.Combine(AppContext.BaseDirectory, APP), COMMAND, absent, world);
            missing.ExpectExit(FAILURE);
            Assert.StartsWith(absent, missing.Error);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static byte[] _Definition(uint id, uint mesh)
    {
        var header = new byte[GEO_ID + WORD];
        var lod = new byte[LOD_MESH + WORD];
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(GEO_ID), id);
        BinaryPrimitives.WriteUInt32LittleEndian(lod.AsSpan(LOD_MESH), mesh);
        return _Chunk(GEOMETRY, [.. _Chunk(GEO_HEADER, header), .. _Chunk(LOD, lod)]);
    }

    private static byte[] _Mesh(uint id, bool broken = false)
    {
        var header = new byte[MESH_ID_OFFSET + WORD];
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(MESH_ID_OFFSET), id);
        var info = _Chunk(MESH_HEADER, header);
        return _Chunk(MESH, broken ? [.. info, .. _Chunk(SUBMESH, [])] : info);
    }

    private static byte[] _Instance(uint id, uint geometry, byte placed, uint? lightMask = null)
        => _Chunk(INSTANCE, _Chunk(INSTANCE_HEADER, _InstanceHeader(id, geometry, placed, lightMask)));

    private static byte[] _InstanceHeader(uint id, uint geometry, byte placed, uint? lightMask = null, float forwardScale = UNIT)
    {
        var data = new byte[lightMask.HasValue ? LIGHT_MASK_OFFSET + WORD : INSTANCE_SIZE];
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(RIGHT), UNIT);
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(FORWARD_Z), UNIT);
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(POSITION), TRANSLATION);
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(SCALE), UNIT);
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(SCALE + WORD), UNIT);
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(SCALE + WORD + WORD), forwardScale);
        data[PLACED] = placed;
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(ID), id);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(DEFINITION), geometry);
        if (lightMask is { } mask)
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(LIGHT_MASK_OFFSET), mask);

        return data;
    }

    private static byte[] _Chunk(string tag, byte[] payload)
    {
        var size = new byte[WORD];
        BinaryPrimitives.WriteInt32LittleEndian(size, WORD + payload.Length);
        return [.. Encoding.ASCII.GetBytes(tag), .. size, .. payload];
    }
}
