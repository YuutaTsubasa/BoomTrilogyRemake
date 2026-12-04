using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LyricBindRigChecks
{
    private const int ZERO = 0, ONE = 1, TWO = 2, ROOT = -1, JOINT = 43, SLOT = 7;
    private const string HERO = "Example", MATERIAL = "body", TEXTURE = "body.dds", BONE = "hip";
    private const float CUTOFF = .3f;
    private static readonly byte[] DDS = [ONE, TWO], PNG = [TWO, ONE];

    [TestMethod]
    public void PreservesSkinBindGeometryAndMaterialThroughTheGlbReader()
    {
        var surface = new LyricSurface(CUTOFF, Vector2.One, Vector2.Zero, null, ZERO, null);
        var part = new CryPart(MATERIAL, SLOT, [Vector3.Zero, Vector3.UnitX, Vector3.UnitY],
            [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ], [Vector2.Zero, Vector2.UnitX, Vector2.UnitY], [ZERO, ONE, TWO])
            { Surface = surface, DiffuseImage = new(TEXTURE, true, DDS) };
        var weight = new VertexSkin(ZERO, ZERO, ZERO, ZERO, Vector4.UnitX);
        var skin = new CryCharacterSkin([new(JOINT, BONE, ROOT, Matrix4x4.CreateTranslation(Vector3.UnitY), Matrix4x4.Identity)], [weight, weight, weight]);
        using var output = new MemoryStream();
        LyricBindRig.Write(HERO, skin, [part], image =>
        {
            CollectionAssert.AreEqual(DDS, image.Bytes.ToArray());
            return PNG;
        }, output);
        var result = LyricHeroAsset.Read(HERO, output.ToArray())!;
        Assert.IsNull(result.Clips);
        CollectionAssert.AreEqual(skin.Bones, result.Bones);
        CollectionAssert.AreEqual(skin.Vertices, result.Vertices);
        var saved = result.Parts.Single();
        Assert.AreEqual((MATERIAL, SLOT, surface), (saved.Material, saved.Slot, saved.Surface));
        CollectionAssert.AreEqual(part.Vertices, saved.Vertices);
        CollectionAssert.AreEqual(part.Normals, saved.Normals);
        CollectionAssert.AreEqual(part.Uv, saved.Uv);
        CollectionAssert.AreEqual(part.Indices, saved.Indices);
        CollectionAssert.AreEqual(DDS, saved.DiffuseImage!.Bytes.ToArray());
    }
}
