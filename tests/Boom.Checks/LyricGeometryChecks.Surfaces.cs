using System.Numerics;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class LyricGeometryChecks
{
    private const string BINDING = "\"name\":\"objects/arch.cgf/stone/trim/7\"";
    private const string SURFACE = """
        ,"extras":{"boomSurface":{"version":1,"lit":false,"cutout":0.3,"scale":[2,3],"offset":[0.5,0.25],
        "beam":0.09,"glass":0.4,"water":{"color":[1,0,0],"specular":[0,1,0],"speed":2,"tiling":3,"bump":4,"power":5,"bias":6}}}
        """;

    [TestMethod]
    public void RestoresLightingUvTransparencyAndWaterFromTheBoundMaterial()
    {
        const float CUTOUT = 0.3f, BEAM = 0.09f, GLASS = 0.4f, U = 0.5f, V = 0.25f;
        const float HORIZONTAL = 2, VERTICAL = 3, BUMP = 4, POWER = 5, BIAS = 6;
        var surface = _Surface(SURFACE);
        Assert.IsNotNull(surface);
        Assert.IsFalse(surface.Lit);
        Assert.AreEqual(CUTOUT, surface.Cutout);
        Assert.AreEqual(BEAM, surface.Beam);
        Assert.AreEqual(GLASS, surface.Glass);
        Assert.AreEqual(new Vector2(HORIZONTAL + U, VERTICAL + V), surface.Map([Vector2.One]).Single());
        Assert.AreEqual(new Liquid(Vector3.UnitX, Vector3.UnitY, HORIZONTAL, VERTICAL, BUMP, POWER, BIAS), surface.Water);
        Assert.IsNull(_Surface(string.Empty));
    }

    [TestMethod]
    [DataRow("\"version\":1", "\"version\":2")]
    [DataRow("[2,3]", "[1]")]
    [DataRow("\"cutout\":0.3", "\"cutout\":1e80")]
    [DataRow("\"power\":5,", "")]
    public void RejectsDamagedBundledSurfaces(string from, string to) =>
        Assert.ThrowsExactly<InvalidDataException>(() => _Surface(SURFACE.Replace(from, to, StringComparison.Ordinal)));

    private static LyricSurface? _Surface(string extra) =>
        LyricSceneGeometry.Read(LEVEL, _File(DOCUMENT.Replace(BINDING, BINDING + extra, StringComparison.Ordinal)))[MESH][FIRST].Surface;
}
