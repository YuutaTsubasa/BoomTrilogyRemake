using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CryMaterialSlotChecks
{
    private const string MODEL = "objects/hero/example.chr", LOCAL = "objects/hero/paint.mtl", PAINT = "paint", DDS = "art/hero.dds";
    private const int FIRST = 0, ONE = 1, TWO = 2, THREE = 3, FOUR = 4;
    private const float HALF = .5f;
    private const string MATERIALS = """
        <Material><SubMaterials>
        <Material Shader="BRB_Illum" Opacity="1"><Textures><Texture Map="Diffuse" File="art\hero.tif"><TexMod TileU="2" OffsetV="0.5"/></Texture></Textures></Material>
        <Material Shader="NoDraw"/><Material Shader="BRB_Glass"/><Material Opacity="0"/>
        <Material Shader="BRB_Liquid"><PublicParams LiquidColor="0,1,0" FlowSpeed="2"/></Material>
        </SubMaterials></Material>
        """;

    [TestMethod]
    public void ReportsEachMissingMaterialOnceAndKeepsTheDefaultAppearance()
    {
        var missing = new List<string>();
        var slots = new CryMaterialSlots(MODEL, _ => null, _ => null, missing.Add);
        var part = new CryPart(PAINT, FIRST, [], [], [], [], Surface: null, DiffuseImage: null);
        Assert.IsNotNull(slots.Resolve(part)?.Surface);
        Assert.IsNull(slots.Resolve(part)?.DiffuseImage);
        CollectionAssert.AreEqual(new[] { Path.GetFileName(LOCAL) }, missing);
    }

    [TestMethod]
    public void ResolvesLocalMaterialSlotsAndTheirOriginalDiffuseTexture()
    {
        var reads = FIRST;
        var slots = new CryMaterialSlots(MODEL, p => p == LOCAL ? XElement.Parse(MATERIALS) : null, p =>
        {
            Assert.AreEqual(DDS, p);
            ++reads;
            return new byte[] { ONE };
        });
        var first = slots.Resolve(Part(FIRST))!.Value;
        Assert.AreEqual(new Vector2(TWO, ONE), first.Surface!.Value.Scale);
        Assert.AreEqual(new Vector2(FIRST, HALF), first.Surface!.Value.Offset);
        Assert.AreEqual((float)FIRST, first.Surface!.Value.Cutout);
        Assert.IsTrue(first.Surface!.Value.Lit);
        Assert.AreEqual(DDS, first.DiffuseImage!.Name);
        Assert.AreSame(first.DiffuseImage, slots.Resolve(Part(FIRST))!.Value.DiffuseImage);
        Assert.AreEqual(ONE, reads);
        Assert.IsNull(slots.Resolve(Part(ONE)));
        Assert.IsNotNull(slots.Resolve(Part(TWO))!.Value.Surface!.Value.Glass);
        Assert.IsNull(slots.Resolve(Part(THREE)));
        var liquid = slots.Resolve(Part(FOUR))!.Value.Surface!.Value;
        Assert.IsFalse(liquid.Lit);
        Assert.AreEqual(Vector3.UnitY, liquid.Water!.Value.Color);
        Assert.AreEqual((float)TWO, liquid.Water!.Value.Speed);

        static CryPart Part(int slot) => new(PAINT, slot, [], [], [], [], Surface: null, DiffuseImage: null);
    }
}
