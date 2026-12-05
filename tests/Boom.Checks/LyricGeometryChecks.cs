using System.Numerics;
using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed partial class LyricGeometryChecks
{
    private const string LEVEL = "example", MESH = "objects/arch.cgf", MATERIAL = "stone/trim";
    private const int SLOT = 7, FIRST = 0, SECOND = 1, THIRD = 2, WORD = 4, HEADER_BYTES = 28, BUFFER_BYTES = 102;
    private const uint MAGIC = 0x46546c67, VERSION = 2, JSON = 0x4e4f534a, BIN = 0x004e4942;
    private const char SPACE = ' ';
    private const string DOCUMENT = """
        {"asset":{"version":"2.0"},"scene":0,"scenes":[{"name":"example","nodes":[0]}],"nodes":[{"mesh":0}],
         "meshes":[{"name":"objects/arch.cgf","primitives":[
            {"attributes":{"POSITION":0,"NORMAL":1,"TEXCOORD_0":2},"indices":3,"material":0},
            {"attributes":{"POSITION":0,"NORMAL":1,"TEXCOORD_0":2},"indices":3,"material":0}]}],
         "materials":[{"name":"objects/arch.cgf/stone/trim/7"}],"buffers":[{"byteLength":102}],
         "bufferViews":[{"buffer":0,"byteLength":36},{"buffer":0,"byteOffset":36,"byteLength":36},
            {"buffer":0,"byteOffset":72,"byteLength":24},{"buffer":0,"byteOffset":96,"byteLength":6}],
         "accessors":[{"bufferView":0,"componentType":5126,"count":3,"type":"VEC3"},
            {"bufferView":1,"componentType":5126,"count":3,"type":"VEC3"},
            {"bufferView":2,"componentType":5126,"count":3,"type":"VEC2"},
            {"bufferView":3,"componentType":5123,"count":3,"type":"SCALAR"}]}
        """;

    [TestMethod]
    public void RestoresSlotPathsTrianglesAndSharedVertexBuffers()
    {
        var parts = LyricSceneGeometry.Read(LEVEL, _File(DOCUMENT))[MESH];
        Assert.AreEqual(MATERIAL, parts[FIRST].Material);
        Assert.AreEqual(SLOT, parts[FIRST].Slot);
        Assert.AreEqual(Vector3.UnitX, parts[FIRST].Vertices[SECOND]);
        CollectionAssert.AreEqual(new[] { FIRST, SECOND, THIRD }, parts[FIRST].Indices);
        Assert.AreSame(parts[FIRST].Vertices, parts[SECOND].Vertices);
        Assert.AreSame(parts[FIRST].Normals, parts[SECOND].Normals);
        Assert.AreSame(parts[FIRST].Uv, parts[SECOND].Uv);
    }

    [TestMethod]
    public void ReadsPackedByteTriangleIndicesInOrder()
    {
        const int INDEX_OFFSET = 96;
        const string SHORT_VIEW = "\"byteLength\":6}", BYTE_VIEW = "\"byteLength\":3}";
        const string SHORT_TYPE = "\"componentType\":5123", BYTE_TYPE = "\"componentType\":5121";
        var json = DOCUMENT.Replace(SHORT_VIEW, BYTE_VIEW, StringComparison.Ordinal)
            .Replace(SHORT_TYPE, BYTE_TYPE, StringComparison.Ordinal);
        var glb = _File(json, populate: bytes => new byte[] { THIRD, FIRST, SECOND }.CopyTo(bytes, INDEX_OFFSET));
        var part = LyricSceneGeometry.Read(LEVEL, glb)[MESH][FIRST];
        CollectionAssert.AreEqual(new[] { THIRD, FIRST, SECOND }, part.Indices);
    }

    [TestMethod]
    [DataRow("example", "wrong-level")]
    [DataRow("/stone/trim/7", "/stone/trim/x")]
    [DataRow("\"byteOffset\":96", "\"byteOffset\":100")]
    [DataRow("\"byteLength\":102", "\"byteLength\":80")]
    [DataRow("\"componentType\":5123", "\"componentType\":5122")]
    [DataRow("\"indices\":3", "\"indices\":3,\"mode\":1")]
    public void RejectsIncompatibleScene(string from, string to) =>
        Assert.ThrowsExactly<InvalidDataException>(() => LyricSceneGeometry.Read(LEVEL, _File(DOCUMENT.Replace(from, to, StringComparison.Ordinal))));

    [TestMethod]
    [DataRow(false, true)]
    [DataRow(true, true)]
    [DataRow(true, false)]
    public void ResolvesMaterialTextureOnceAndPrefersItsDdsAlternative(bool dds, bool fallback)
    {
        const string BINDING = "\"name\":\"objects/arch.cgf/stone/trim/7\"";
        const string PBR = ",\"pbrMetallicRoughness\":{\"baseColorTexture\":{\"index\":0}}";
        const string BUFFERS = "\"buffers\":", TEXTURE = "stone", COMPRESSED_NAME = "compressed";
        const string ALTERNATE = "\"extensions\":{\"MSFT_texture_dds\":{\"source\":1}}";
        const string IMAGES = "\"images\":[{\"name\":\"stone\",\"bufferView\":0,\"mimeType\":\"image/png\"},"
            + "{\"name\":\"compressed\",\"bufferView\":2,\"mimeType\":\"image/vnd-ms.dds\"}],";
        const string BEGIN = "\"textures\":[{", FALLBACK = "\"source\":0", SEPARATOR = ",", END = "}],";
        const int POSITION_BYTES = 36, UV_BYTES = 24;
        var json = DOCUMENT.Replace(BINDING, BINDING + PBR, StringComparison.Ordinal)
            .Replace(BUFFERS, IMAGES + BEGIN + string.Join(SEPARATOR, new[] { fallback ? FALLBACK : null, dds ? ALTERNATE : null }.OfType<string>()) + END + BUFFERS, StringComparison.Ordinal);
        var sections = LyricSceneGeometry.Read(LEVEL, _File(json))[MESH];
        var image = sections[FIRST].DiffuseImage;
        Assert.IsNotNull(image);
        Assert.AreSame(image, sections[SECOND].DiffuseImage);
        Assert.AreEqual(fallback ? TEXTURE : COMPRESSED_NAME, image.Name);
        Assert.AreEqual(dds, image.IsDds);
        Assert.AreEqual(dds ? UV_BYTES : POSITION_BYTES, image.Bytes.Length);
    }

    private const string ORIGINAL_NODE = "\"nodes\":[{\"mesh\":0}]";
    private const string BRUSH_NODES = """
        "nodes":[{"name":"example","children":[1,2],"extras":{"boomBrushLayout":1}},
         {"mesh":0,"matrix":[1,0,0,0,0,1,0,0,0,0,1,0,2,3,4,1],
          "extras":{"boomBrush":{"min":[1,2,3],"max":[3,4,5],"layer":7}}},{"mesh":0}]
        """;

    [TestMethod]
    public void ReadsStaticPlacementsInMissionCoordinatesAndLeavesDynamicPropsToTheGame()
    {
        const int Y = 3, Z = 4;
        var glb = _File(DOCUMENT.Replace(ORIGINAL_NODE, BRUSH_NODES, StringComparison.Ordinal));
        var scene = LyricSceneGeometry.ReadScene(LEVEL, glb);
        var brush = scene.Brushes!.Single();
        Assert.AreEqual(MESH, brush.Path);
        Assert.AreEqual(SLOT, brush.Layer);
        Assert.AreEqual(new Vector3(THIRD, Y, Z), brush.Transform.Translation);
        Assert.AreEqual(new Vector3(SECOND, THIRD, Y), brush.Minimum);
        Assert.IsTrue(scene.Meshes.ContainsKey(brush.Path));
    }

    [TestMethod]
    public void OlderSceneCanUseTheOriginalTerrainLayout() =>
        Assert.IsNull(LyricSceneGeometry.ReadScene(LEVEL, _File(DOCUMENT)).Brushes);

    [TestMethod]
    [DataRow("\"layer\":7", "\"layer\":\"seven\"")]
    [DataRow("\"min\":[1,2,3]", "\"min\":[30,2,3]")]
    [DataRow("\"boomBrushLayout\":1", "\"boomBrushLayout\":2")]
    public void RejectsAnInvalidBundledBrush(string before, string after)
    {
        var nodes = BRUSH_NODES.Replace(before, after, StringComparison.Ordinal);
        var glb = _File(DOCUMENT.Replace(ORIGINAL_NODE, nodes, StringComparison.Ordinal));
        Assert.ThrowsExactly<InvalidDataException>(() => LyricSceneGeometry.ReadScene(LEVEL, glb));
    }

    private static byte[] _File(string json, int length = BUFFER_BYTES, Action<byte[]>? populate = null)
    {
        const int POSITION_X = 12, INDICES = 96;
        var text = Encoding.UTF8.GetBytes(json.PadRight(Align(json.Length), SPACE));
        var bytes = new byte[Align(length)];
        using (var data = new BinaryWriter(new MemoryStream(bytes)))
        {
            data.Seek(POSITION_X, SeekOrigin.Begin);
            data.Write(Vector3.UnitX.X);
            data.Seek(INDICES, SeekOrigin.Begin);
            data.Write((ushort)FIRST);
            data.Write((ushort)SECOND);
            data.Write((ushort)THIRD);
        }

        populate?.Invoke(bytes);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(MAGIC);
        writer.Write(VERSION);
        writer.Write(HEADER_BYTES + text.Length + bytes.Length);
        writer.Write(text.Length);
        writer.Write(JSON);
        writer.Write(text);
        writer.Write(bytes.Length);
        writer.Write(BIN);
        writer.Write(bytes);
        return stream.ToArray();

        static int Align(int value) => value + (WORD - value % WORD) % WORD;
    }
}
