using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class LyricGeometryChecks
{
    private const int COOK_END = 45, COOK_START = 41, CHANNEL_KEYS = 2, COOK_LAST_KEY = 2;

    [TestMethod]
    public void BakesPlayableJointTracksAndKeepsTheBindRig()
    {
        var bind = _RigFile(MARKER);
        var database = DbaLibraryChecks.BindClip(HIP, COOK_END);
        using var output = new MemoryStream();
        LyricMotionCook.Write(output, bind, database);
        var cooked = LyricHeroAsset.Read(LEVEL, output.ToArray())!;
        var original = LyricHeroAsset.Read(LEVEL, bind)!;
        CollectionAssert.AreEqual(original.Bones, cooked.Bones);
        CollectionAssert.AreEqual(original.Vertices, cooked.Vertices);
        var clip = cooked.Clips!.Single();
        Assert.AreEqual((COOK_START, COOK_END), (clip.Start, clip.End));
        var track = clip.Pose.Value.Tracks[HIP];
        Assert.AreEqual(CHANNEL_KEYS, track.Rotation!.Value.Frames.Length);
        CollectionAssert.AreEqual(new float[] { FIRST, COOK_LAST_KEY }, track.Translation!.Value.Frames);
        CollectionAssert.AreEqual(new Vector4[] { Vector4.UnitX, Vector4.UnitY }, track.Translation!.Value.Values);
        Assert.ThrowsExactly<InvalidDataException>(() => LyricMotionCook.Write(Stream.Null, output.ToArray(), database));
    }

    [TestMethod]
    public void RejectsAnAnimationJointAbsentFromTheSkinBeforeWritingTheOutput()
    {
        var database = DbaLibraryChecks.BindClip(HIP + SECOND, COOK_END);
        using var output = new MemoryStream();
        Assert.ThrowsExactly<InvalidDataException>(() => LyricMotionCook.Write(output, _RigFile(MARKER), database));
        Assert.AreEqual((long)FIRST, output.Length);
    }
}
