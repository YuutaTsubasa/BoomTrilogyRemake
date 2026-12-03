using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class AtlasLayoutChecks
{
    private const string TRIANGLE = """{"root":"Root","texture":"atlas.tga","meshes":{"portrait":{"positions":[{"x":0,"y":0},{"x":1,"y":0},{"x":0,"y":1}],"texCoords":[{"x":0,"y":1},{"x":0,"y":0},{"x":1,"y":1}],"indices":[0,1,2]}}}""";
    private const string MESHES = "meshes", PORTRAIT = "portrait", POSITIONS = "positions", UV = "texCoords";
    private const int FIRST = 0, NEXT = 1;

    [TestMethod]
    public void KeepsTriangleOrderAndIndependentTextureCoordinates()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(TRIANGLE));
        var mesh = AtlasLayout.Read(stream).Meshes[PORTRAIT];
        Assert.AreEqual(new AtlasPoint(FIRST, FIRST), mesh.Positions[FIRST]);
        Assert.AreEqual(new AtlasPoint(FIRST, NEXT), mesh.TexCoords[FIRST]);
        Assert.AreEqual(NEXT, mesh.Indices[NEXT]);
        Assert.IsTrue(stream.CanRead);
    }

    [TestMethod]
    [DataRow("indices", "[0,1,3]")]
    [DataRow("indices", "[0,1]")]
    [DataRow(UV, "[{\"x\":1,\"y\":0}]")]
    public void RejectsUnusableTriangles(string key, string replacement)
    {
        var document = JsonNode.Parse(TRIANGLE)!;
        document[MESHES]![PORTRAIT]![key] = JsonNode.Parse(replacement);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(document.ToJsonString()));
        Assert.ThrowsExactly<InvalidDataException>(() => AtlasLayout.Read(stream));
    }

    [TestMethod]
    public void RequiresBothComponentsOfEveryPoint()
    {
        const string Y = "y";
        var document = JsonNode.Parse(TRIANGLE)!;
        document[MESHES]![PORTRAIT]![POSITIONS]![FIRST]!.AsObject().Remove(Y);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(document.ToJsonString()));
        var error = Assert.ThrowsExactly<InvalidDataException>(() => AtlasLayout.Read(stream));
        Assert.IsInstanceOfType<JsonException>(error.InnerException);
    }
}
