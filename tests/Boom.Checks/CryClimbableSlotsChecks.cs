using System.Text;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CryClimbableSlotsChecks
{
    private const string MATERIAL = "wall", CLIMB_MODEL = "objects/a/rock.cgf", PLAIN_MODEL = "objects/b/rock.cgf", BARE_MODEL = "objects/c/rock.cgf";
    private const string CLIMB_FILE = "objects/a/wall.mtl", PLAIN_FILE = "objects/b/wall.mtl", ROOT_MODEL = "objects/d/rock.cgf", ROOT_FILE = "wall.mtl";
    private const string CLIMB = """<Material><SubMaterials><Material SurfaceType="mat_brb_climbable"/></SubMaterials></Material>""";
    private const string PLAIN = """<Material><SubMaterials><Material SurfaceType="mat_default"/></SubMaterials></Material>""";
    private const int FACE = 0;
    private static readonly CryCollisionShape SHAPE = new CryCollisionShape([], [],
        Material: MATERIAL, DefaultSlot: CryCollisionShape.NO_SLOT, FaceSlots: null);

    [TestMethod]
    public void SameNamedMaterialsInDifferentFoldersKeepTheirOwnSurfaceInEitherReadOrder()
    {
        var files = new Dictionary<string, string> { [CLIMB_FILE] = CLIMB, [PLAIN_FILE] = PLAIN };

        var climbFirst = _Slots(files);
        Assert.IsTrue(climbFirst.Climbable(CLIMB_MODEL, SHAPE, FACE));
        Assert.IsFalse(climbFirst.Climbable(PLAIN_MODEL, SHAPE, FACE));
        Assert.IsFalse(climbFirst.Climbable(BARE_MODEL, SHAPE, FACE));

        var plainFirst = _Slots(files);
        Assert.IsFalse(plainFirst.Climbable(BARE_MODEL, SHAPE, FACE));
        Assert.IsFalse(plainFirst.Climbable(PLAIN_MODEL, SHAPE, FACE));
        Assert.IsTrue(plainFirst.Climbable(CLIMB_MODEL, SHAPE, FACE));
    }

    [TestMethod]
    public void AMaterialPathThatResolvesFromTheRootWinsForEveryModel()
    {
        var slots = _Slots(new Dictionary<string, string> { [ROOT_FILE] = CLIMB, [PLAIN_FILE] = PLAIN });

        Assert.IsTrue(slots.Climbable(PLAIN_MODEL, SHAPE, FACE));
        Assert.IsTrue(slots.Climbable(ROOT_MODEL, SHAPE, FACE));
    }

    private static CryClimbableSlots _Slots(IReadOnlyDictionary<string, string> files) =>
        new(path => files.TryGetValue(path, out var text) ? Encoding.UTF8.GetBytes(text) : (ReadOnlyMemory<byte>?)null);
}
